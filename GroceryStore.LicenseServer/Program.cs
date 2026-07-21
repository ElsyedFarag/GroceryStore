using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

// ============================================================================================
// GroceryStore.LicenseServer
//
// A small, standalone activation server for GroceryStore.Web. It is NOT part of the store
// app itself — you deploy this once on your own server (or a cheap VPS) and every copy of
// GroceryStore.Web you sell talks to it to activate / periodically re-validate its license.
//
// It owns an RSA key pair used to sign license tokens:
//   - keys/private.pem  -> stays ONLY on this server. Never ships to a customer.
//   - keys/public.pem   -> copy its contents into each customer's appsettings.json
//                          (Licensing:ServerPublicKey) so the client can verify tokens offline
//                          without ever being able to forge one (it never sees the private key).
//
// See README.md in this folder for deployment + how to issue a key to a new customer.
// ============================================================================================

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.UseStaticFiles();

var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
Directory.CreateDirectory(dataDir);
var dbPath = Path.Combine(dataDir, "licenses.db");
var connectionString = $"Data Source={dbPath}";

var keysDir = Path.Combine(AppContext.BaseDirectory, "keys");
Directory.CreateDirectory(keysDir);
var rsa = LoadOrCreateSigningKey(keysDir);

var adminKey = builder.Configuration["AdminKey"]
    ?? Environment.GetEnvironmentVariable("LICENSE_ADMIN_KEY")
    ?? throw new InvalidOperationException(
        "Set an AdminKey in appsettings.json or the LICENSE_ADMIN_KEY env var before running — " +
        "this protects the key-generation/revocation endpoints.");

InitializeDatabase(connectionString);

// How long a locally-cached, signed token stays valid before the client MUST reach this
// server again to refresh it. This is the practical "how long can someone stay offline"
// window. Keep it short enough to make a leaked/shared install painful, long enough that a
// store with patchy internet isn't locked out mid-shift.
var tokenRollingValidityDays = builder.Configuration.GetValue<double?>("TokenRollingValidityDays") ?? 7.0;

// ---------------------------------------------------------------------------------------
// Admin endpoints — protected by X-Admin-Key header. Use these yourself (e.g. via curl or
// Postman) when you sell a new copy, never expose the admin key to a customer.
// ---------------------------------------------------------------------------------------

app.MapPost("/api/admin/licenses", (CreateLicenseRequest req, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(req.CustomerName)) return Results.BadRequest("CustomerName is required.");

    var key = GenerateLicenseKey();
    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        INSERT INTO Licenses (LicenseKey, CustomerName, Notes, CreatedAtUtc, ExpiresAtUtc, HardwareId, IsRevoked)
        VALUES ($key, $customer, $notes, $created, $expires, NULL, 0)
        """;
    cmd.Parameters.AddWithValue("$key", key);
    cmd.Parameters.AddWithValue("$customer", req.CustomerName);
    cmd.Parameters.AddWithValue("$notes", (object?)req.Notes ?? DBNull.Value);
    cmd.Parameters.AddWithValue("$created", DateTime.UtcNow.ToString("O"));
    cmd.Parameters.AddWithValue("$expires", (object?)req.ExpiresAtUtc?.ToString("O") ?? DBNull.Value);
    cmd.ExecuteNonQuery();

    return Results.Ok(new { licenseKey = key });
});

app.MapGet("/api/admin/licenses", (HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = "SELECT LicenseKey, CustomerName, Notes, CreatedAtUtc, ExpiresAtUtc, HardwareId, IsRevoked FROM Licenses ORDER BY CreatedAtUtc DESC";
    using var reader = cmd.ExecuteReader();
    var results = new List<object>();
    while (reader.Read())
    {
        results.Add(new
        {
            licenseKey = reader.GetString(0),
            customerName = reader.GetString(1),
            notes = reader.IsDBNull(2) ? null : reader.GetString(2),
            createdAtUtc = reader.GetString(3),
            expiresAtUtc = reader.IsDBNull(4) ? null : reader.GetString(4),
            hardwareId = reader.IsDBNull(5) ? null : reader.GetString(5),
            isRevoked = reader.GetInt32(6) == 1
        });
    }
    return Results.Ok(results);
});

app.MapPost("/api/admin/licenses/{licenseKey}/revoke", (string licenseKey, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = "UPDATE Licenses SET IsRevoked = 1 WHERE LicenseKey = $key";
    cmd.Parameters.AddWithValue("$key", licenseKey);
    var affected = cmd.ExecuteNonQuery();
    return affected == 0 ? Results.NotFound() : Results.Ok(new { revoked = true });
});

// Lets a customer move their own install to a new PC (e.g. after a hardware upgrade)
// without you having to touch the database by hand.
app.MapPost("/api/admin/licenses/{licenseKey}/reset-device", (string licenseKey, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = "UPDATE Licenses SET HardwareId = NULL WHERE LicenseKey = $key";
    cmd.Parameters.AddWithValue("$key", licenseKey);
    var affected = cmd.ExecuteNonQuery();
    return affected == 0 ? Results.NotFound() : Results.Ok(new { reset = true });
});

// ---------------------------------------------------------------------------------------
// Client-facing endpoints — called by GroceryStore.Web itself. No admin key needed, but a
// license key + the requesting machine's hardware id are always required.
// ---------------------------------------------------------------------------------------

app.MapPost("/api/activate", (ActivateRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.LicenseKey) || string.IsNullOrWhiteSpace(req.HardwareId))
        return Results.BadRequest("licenseKey and hardwareId are required.");

    using var conn = new SqliteConnection(connectionString);
    conn.Open();

    var license = ReadLicense(conn, req.LicenseKey);
    if (license is null) return Results.NotFound(new { error = "invalid_key" });
    if (license.IsRevoked) return Results.Json(new { error = "revoked" }, statusCode: 403);
    if (license.ExpiresAtUtc is { } exp && exp < DateTime.UtcNow)
        return Results.Json(new { error = "expired" }, statusCode: 403);

    if (license.HardwareId is null)
    {
        // First activation — bind this key to this machine for good.
        var bind = conn.CreateCommand();
        bind.CommandText = "UPDATE Licenses SET HardwareId = $hw WHERE LicenseKey = $key";
        bind.Parameters.AddWithValue("$hw", req.HardwareId);
        bind.Parameters.AddWithValue("$key", req.LicenseKey);
        bind.ExecuteNonQuery();
    }
    else if (!string.Equals(license.HardwareId, req.HardwareId, StringComparison.Ordinal))
    {
        // Someone is trying to activate the same key on a second machine — this is exactly
        // the "customer redistributed it" case. Refuse.
        return Results.Json(new { error = "already_activated_elsewhere" }, statusCode: 409);
    }

    var token = IssueToken(rsa, req.LicenseKey, req.HardwareId, license.CustomerName, license.ExpiresAtUtc, tokenRollingValidityDays);
    return Results.Ok(token);
});

app.MapPost("/api/validate", (ActivateRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.LicenseKey) || string.IsNullOrWhiteSpace(req.HardwareId))
        return Results.BadRequest("licenseKey and hardwareId are required.");

    using var conn = new SqliteConnection(connectionString);
    conn.Open();

    var license = ReadLicense(conn, req.LicenseKey);
    if (license is null) return Results.NotFound(new { error = "invalid_key" });
    if (license.IsRevoked) return Results.Json(new { error = "revoked" }, statusCode: 403);
    if (license.ExpiresAtUtc is { } exp && exp < DateTime.UtcNow)
        return Results.Json(new { error = "expired" }, statusCode: 403);
    if (license.HardwareId is null || !string.Equals(license.HardwareId, req.HardwareId, StringComparison.Ordinal))
        return Results.Json(new { error = "hardware_mismatch" }, statusCode: 409);

    var token = IssueToken(rsa, req.LicenseKey, req.HardwareId, license.CustomerName, license.ExpiresAtUtc, tokenRollingValidityDays);
    return Results.Ok(token);
});

// ---------------------------------------------------------------------------------------
// Announcements — one-way messages FROM you (the app owner) TO customer installs. Leave
// targetLicenseKey out (or null) to broadcast to every install; set it to reach one customer
// only. Delivered the next time each install's OwnerAnnouncementPollingJob checks in (see
// GroceryStore.Infrastructure/BackgroundJobs), and shown there as a normal bell notification.
// ---------------------------------------------------------------------------------------

app.MapPost("/api/admin/announcements", (CreateAnnouncementRequest req, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(req.Message)) return Results.BadRequest("Message is required.");

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        INSERT INTO Announcements (Message, TargetLicenseKey, CreatedAtUtc, ExpiresAtUtc)
        VALUES ($message, $target, $created, $expires);
        SELECT last_insert_rowid();
        """;
    cmd.Parameters.AddWithValue("$message", req.Message.Trim());
    cmd.Parameters.AddWithValue("$target", (object?)req.TargetLicenseKey ?? DBNull.Value);
    cmd.Parameters.AddWithValue("$created", DateTime.UtcNow.ToString("O"));
    cmd.Parameters.AddWithValue("$expires", (object?)req.ExpiresAtUtc?.ToString("O") ?? DBNull.Value);
    var id = (long)cmd.ExecuteScalar()!;

    return Results.Ok(new { id });
});

app.MapGet("/api/admin/announcements", (HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        SELECT a.Id, a.Message, a.TargetLicenseKey, a.CreatedAtUtc, a.ExpiresAtUtc, l.CustomerName
        FROM Announcements a
        LEFT JOIN Licenses l ON l.LicenseKey = a.TargetLicenseKey
        ORDER BY a.Id DESC
        """;
    using var reader = cmd.ExecuteReader();
    var results = new List<object>();
    while (reader.Read())
    {
        results.Add(new
        {
            id = reader.GetInt64(0),
            message = reader.GetString(1),
            targetLicenseKey = reader.IsDBNull(2) ? null : reader.GetString(2),
            targetCustomerName = reader.IsDBNull(5) ? null : reader.GetString(5),
            createdAtUtc = reader.GetString(3),
            expiresAtUtc = reader.IsDBNull(4) ? null : reader.GetString(4)
        });
    }
    return Results.Ok(results);
});

app.MapDelete("/api/admin/announcements/{id:long}", (long id, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = "DELETE FROM Announcements WHERE Id = $id";
    cmd.Parameters.AddWithValue("$id", id);
    var affected = cmd.ExecuteNonQuery();
    return affected == 0 ? Results.NotFound() : Results.Ok(new { deleted = true });
});

// Client-facing: no admin key needed, just a license key. Returns only announcements aimed at
// this install (broadcasts with no TargetLicenseKey, or ones targeted at this exact key) that
// haven't expired yet.
app.MapGet("/api/announcements", (string licenseKey, HttpRequest http) =>
{
    if (string.IsNullOrWhiteSpace(licenseKey)) return Results.BadRequest("licenseKey is required.");

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        SELECT Id, Message, CreatedAtUtc, ExpiresAtUtc
        FROM Announcements
        WHERE (TargetLicenseKey IS NULL OR TargetLicenseKey = $key)
          AND (ExpiresAtUtc IS NULL OR ExpiresAtUtc > $now)
        ORDER BY Id ASC
        """;
    cmd.Parameters.AddWithValue("$key", licenseKey);
    cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
    using var reader = cmd.ExecuteReader();
    var results = new List<object>();
    while (reader.Read())
    {
        results.Add(new
        {
            id = reader.GetInt32(0),
            message = reader.GetString(1),
            createdAtUtc = reader.GetString(2),
            expiresAtUtc = reader.IsDBNull(3) ? null : reader.GetString(3)
        });
    }
    return Results.Ok(results);
});

app.MapGet("/", () => Results.Ok(new { service = "GroceryStore.LicenseServer", status = "running" }));

app.Run();

// ============================================================================================
// Helpers
// ============================================================================================

static bool IsAdmin(HttpRequest http, string adminKey) =>
    http.Headers.TryGetValue("X-Admin-Key", out var provided) &&
    CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided.ToString()), Encoding.UTF8.GetBytes(adminKey));

static string GenerateLicenseKey()
{
    // 4 groups of 5 base32-ish uppercase alphanumeric chars, easy to type/read over the phone.
    const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O/1/I ambiguity
    Span<byte> bytes = stackalloc byte[20];
    RandomNumberGenerator.Fill(bytes);
    var sb = new StringBuilder();
    for (var i = 0; i < 20; i++)
    {
        if (i > 0 && i % 5 == 0) sb.Append('-');
        sb.Append(alphabet[bytes[i] % alphabet.Length]);
    }
    return sb.ToString();
}

static LicenseRow? ReadLicense(SqliteConnection conn, string licenseKey)
{
    var cmd = conn.CreateCommand();
    cmd.CommandText = "SELECT CustomerName, ExpiresAtUtc, HardwareId, IsRevoked FROM Licenses WHERE LicenseKey = $key";
    cmd.Parameters.AddWithValue("$key", licenseKey);
    using var reader = cmd.ExecuteReader();
    if (!reader.Read()) return null;

    return new LicenseRow(
        CustomerName: reader.GetString(0),
        ExpiresAtUtc: reader.IsDBNull(1) ? null : DateTime.Parse(reader.GetString(1)).ToUniversalTime(),
        HardwareId: reader.IsDBNull(2) ? null : reader.GetString(2),
        IsRevoked: reader.GetInt32(3) == 1);
}

static object IssueToken(RSA rsa, string licenseKey, string hardwareId, string customerName,
    DateTime? licenseExpiresAtUtc, double tokenRollingValidityDays)
{
    var payload = new
    {
        licenseKey,
        hardwareId,
        customerName,
        issuedAtUtc = DateTime.UtcNow,
        licenseExpiresAtUtc,
        tokenValidUntilUtc = DateTime.UtcNow.AddDays(tokenRollingValidityDays)
    };
    var payloadJson = JsonSerializer.Serialize(payload);
    var payloadBytes = Encoding.UTF8.GetBytes(payloadJson);
    var signature = rsa.SignData(payloadBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

    return new
    {
        payload = Convert.ToBase64String(payloadBytes),
        signature = Convert.ToBase64String(signature)
    };
}

static RSA LoadOrCreateSigningKey(string keysDir)
{
    var privatePath = Path.Combine(keysDir, "private.pem");
    var publicPath = Path.Combine(keysDir, "public.pem");
    var rsa = RSA.Create(3072);

    if (File.Exists(privatePath))
    {
        rsa.ImportFromPem(File.ReadAllText(privatePath));
        return rsa;
    }

    // First run on this server: mint a fresh key pair. Back up private.pem somewhere safe —
    // if you lose it you'll have to reissue new public keys to every customer install.
    File.WriteAllText(privatePath, rsa.ExportRSAPrivateKeyPem());
    File.WriteAllText(publicPath, rsa.ExportRSAPublicKeyPem());
    Console.WriteLine($"[GroceryStore.LicenseServer] Generated a new signing key pair in {keysDir}.");
    Console.WriteLine("[GroceryStore.LicenseServer] Copy keys/public.pem into every customer's appsettings.json (Licensing:ServerPublicKey).");
    Console.WriteLine("[GroceryStore.LicenseServer] Back up keys/private.pem somewhere safe — it never leaves this server.");
    return rsa;
}

static void InitializeDatabase(string connectionString)
{
    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        CREATE TABLE IF NOT EXISTS Licenses (
            LicenseKey    TEXT PRIMARY KEY,
            CustomerName  TEXT NOT NULL,
            Notes         TEXT NULL,
            CreatedAtUtc  TEXT NOT NULL,
            ExpiresAtUtc  TEXT NULL,
            HardwareId    TEXT NULL,
            IsRevoked     INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS Announcements (
            Id               INTEGER PRIMARY KEY AUTOINCREMENT,
            Message          TEXT NOT NULL,
            TargetLicenseKey TEXT NULL,
            CreatedAtUtc     TEXT NOT NULL,
            ExpiresAtUtc     TEXT NULL
        );
        """;
    cmd.ExecuteNonQuery();
}

record CreateLicenseRequest(string CustomerName, string? Notes, DateTime? ExpiresAtUtc);
record ActivateRequest(string LicenseKey, string HardwareId);
record LicenseRow(string CustomerName, DateTime? ExpiresAtUtc, string? HardwareId, bool IsRevoked);
record CreateAnnouncementRequest(string Message, string? TargetLicenseKey, DateTime? ExpiresAtUtc);
