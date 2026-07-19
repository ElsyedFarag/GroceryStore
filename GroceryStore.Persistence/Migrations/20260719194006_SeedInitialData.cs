using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroceryStore.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedInitialData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var seedDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            // ---------------- Units ----------------
            migrationBuilder.InsertData(
                table: "Units",
                columns: new[] { "Id", "Name", "Symbol", "CreatedAt", "CreatedBy", "UpdatedAt", "UpdatedBy", "IsDeleted" },
                values: new object[,]
                {
                    { 1, "كيلوجرام", "كجم", seedDate, null, null, null, false },
                    { 2, "جرام", "جم", seedDate, null, null, null, false },
                    { 3, "قطعة", "قطعة", seedDate, null, null, null, false },
                    { 4, "لتر", "لتر", seedDate, null, null, null, false },
                    { 5, "مللي لتر", "مل", seedDate, null, null, null, false },
                    { 6, "كرتونة", "كرتونة", seedDate, null, null, null, false },
                    { 7, "عبوة", "عبوة", seedDate, null, null, null, false },
                    { 8, "علبة", "علبة", seedDate, null, null, null, false },
                    { 9, "دستة", "دستة", seedDate, null, null, null, false },
                    { 10, "باكيت", "باكيت", seedDate, null, null, null, false }
                });

            // ---------------- Categories ----------------
            migrationBuilder.InsertData(
                table: "Categories",
                columns: new[] { "Id", "Name", "Description", "CreatedAt", "CreatedBy", "UpdatedAt", "UpdatedBy", "IsDeleted" },
                values: new object[,]
                {
                    { 1, "مواد غذائية", "أرز، سكر، زيت، معلبات وغيرها", seedDate, null, null, null, false },
                    { 2, "ألبان ومنتجاتها", "لبن، جبن، زبادي، زبدة", seedDate, null, null, null, false },
                    { 3, "مشروبات", "مياه، عصائر، مشروبات غازية", seedDate, null, null, null, false },
                    { 4, "خضروات وفواكه", "خضروات وفواكه طازجة", seedDate, null, null, null, false },
                    { 5, "لحوم ودواجن", "لحوم طازجة ومجمدة ودواجن", seedDate, null, null, null, false },
                    { 6, "مخبوزات", "خبز، معجنات، بسكويت", seedDate, null, null, null, false },
                    { 7, "منظفات ومستلزمات منزلية", "منظفات ومساحيق ومعطرات", seedDate, null, null, null, false },
                    { 8, "عناية شخصية", "شامبو، صابون، معجون أسنان", seedDate, null, null, null, false },
                    { 9, "مجمدات", "أسماك وخضروات ومنتجات مجمدة", seedDate, null, null, null, false },
                    { 10, "مستلزمات أطفال", "حفاضات وألبان ومستلزمات عناية للأطفال", seedDate, null, null, null, false }
                });

            // ---------------- Products ----------------
            migrationBuilder.InsertData(
                table: "Products",
                columns: new[]
                {
                    "Id", "Name", "Barcode", "Description", "CategoryId", "UnitId",
                    "PurchasePrice", "SellingPrice", "CurrentStock", "MinimumStock",
                    "ExpiryDate", "ImagePath", "IsActive",
                    "CreatedAt", "CreatedBy", "UpdatedAt", "UpdatedBy", "IsDeleted"
                },
                values: new object[,]
                {
                    { 1, "أرز أبيض مصري", "6221031000019", "أرز أبيض درجة أولى", 1, 1,
                      25.00m, 32.00m, 100.000m, 10.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 2, "سكر أبيض", "6221031000026", "سكر أبيض ناعم", 1, 1,
                      20.00m, 26.00m, 80.000m, 10.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 3, "زيت عباد الشمس 1 لتر", "6221031000033", "زيت طعام عباد الشمس", 1, 4,
                      45.00m, 55.00m, 60.000m, 5.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 4, "لبن جهينة كامل الدسم 1 لتر", "6221031000040", "لبن طازج كامل الدسم", 2, 4,
                      22.00m, 28.00m, 40.000m, 10.000m,
                      seedDate.AddDays(14), null, true,
                      seedDate, null, null, null, false },

                    { 5, "جبنة بيضاء 500 جرام", "6221031000057", "جبنة بيضاء طرية", 2, 8,
                      35.00m, 45.00m, 30.000m, 5.000m,
                      seedDate.AddDays(30), null, true,
                      seedDate, null, null, null, false },

                    { 6, "مياه معدنية 1.5 لتر", "6221031000064", "مياه معدنية طبيعية", 3, 4,
                      4.00m, 6.00m, 200.000m, 24.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 7, "عصير مانجو 1 لتر", "6221031000071", "عصير مانجو طبيعي", 3, 4,
                      15.00m, 20.00m, 50.000m, 10.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 8, "طماطم طازجة", "6221031000088", "طماطم طازجة درجة أولى", 4, 1,
                      8.00m, 12.00m, 70.000m, 10.000m,
                      seedDate.AddDays(7), null, true,
                      seedDate, null, null, null, false },

                    { 9, "موز", "6221031000095", "موز طازج", 4, 1,
                      12.00m, 18.00m, 45.000m, 10.000m,
                      seedDate.AddDays(5), null, true,
                      seedDate, null, null, null, false },

                    { 10, "صدور دجاج مجمدة 1 كجم", "6221031000101", "صدور دجاج مجمدة", 5, 1,
                      70.00m, 90.00m, 25.000m, 5.000m,
                      seedDate.AddMonths(6), null, true,
                      seedDate, null, null, null, false },

                    { 11, "خبز فينو", "6221031000118", "خبز فينو طازج", 6, 3,
                      1.00m, 1.50m, 150.000m, 20.000m,
                      seedDate.AddDays(2), null, true,
                      seedDate, null, null, null, false },

                    { 12, "بسكويت شاي", "6221031000125", "بسكويت شاي عادي", 6, 8,
                      6.00m, 9.00m, 90.000m, 15.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 13, "سائل غسيل أطباق", "6221031000132", "سائل غسيل أطباق 500 مل", 7, 5,
                      12.00m, 17.00m, 40.000m, 10.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 14, "مسحوق غسيل 1 كجم", "6221031000149", "مسحوق غسيل ملابس", 7, 1,
                      30.00m, 40.00m, 35.000m, 5.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 15, "شامبو للشعر الجاف", "6221031000156", "شامبو 400 مل", 8, 5,
                      25.00m, 35.00m, 20.000m, 5.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 16, "معجون أسنان", "6221031000163", "معجون أسنان 100 مل", 8, 5,
                      10.00m, 15.00m, 60.000m, 10.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    // ---------- إضافات جديدة ----------

                    { 17, "معكرونة سباجيتي 500 جم", "6221031000170", "معكرونة سباجيتي إيطالية", 1, 7,
                      8.00m, 12.00m, 120.000m, 20.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 18, "شاي أحمر 100 كيس", "6221031000187", "شاي أحمر فاخر", 1, 8,
                      28.00m, 38.00m, 50.000m, 10.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 19, "قهوة سريعة الذوبان 200 جم", "6221031000194", "قهوة سريعة التحضير", 1, 8,
                      55.00m, 70.00m, 30.000m, 5.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 20, "عدس أصفر", "6221031000200", "عدس أصفر مجروش", 1, 1,
                      30.00m, 38.00m, 60.000m, 10.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 21, "فول مدمس معلب", "6221031000217", "علبة فول مدمس جاهز", 1, 8,
                      7.00m, 10.00m, 100.000m, 20.000m,
                      seedDate.AddMonths(12), null, true,
                      seedDate, null, null, null, false },

                    { 22, "زبادي بلدي", "6221031000224", "زبادي بلدي طازج", 2, 8,
                      6.00m, 9.00m, 80.000m, 15.000m,
                      seedDate.AddDays(10), null, true,
                      seedDate, null, null, null, false },

                    { 23, "زبدة 200 جم", "6221031000231", "زبدة طبيعية", 2, 8,
                      40.00m, 52.00m, 25.000m, 5.000m,
                      seedDate.AddDays(60), null, true,
                      seedDate, null, null, null, false },

                    { 24, "حليب مجفف 400 جم", "6221031000248", "حليب بودرة كامل الدسم", 2, 8,
                      65.00m, 80.00m, 20.000m, 5.000m,
                      seedDate.AddMonths(9), null, true,
                      seedDate, null, null, null, false },

                    { 25, "عصير برتقال 1 لتر", "6221031000255", "عصير برتقال طبيعي", 3, 4,
                      15.00m, 20.00m, 45.000m, 10.000m,
                      seedDate.AddDays(20), null, true,
                      seedDate, null, null, null, false },

                    { 26, "مشروب غازي كولا 330 مل", "6221031000262", "مشروب غازي علبة", 3, 3,
                      5.00m, 7.50m, 150.000m, 24.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 27, "شاي مثلج 500 مل", "6221031000279", "مشروب شاي مثلج بالليمون", 3, 4,
                      9.00m, 13.00m, 60.000m, 10.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 28, "بطاطس", "6221031000286", "بطاطس طازجة", 4, 1,
                      7.00m, 10.00m, 90.000m, 15.000m,
                      seedDate.AddDays(20), null, true,
                      seedDate, null, null, null, false },

                    { 29, "بصل", "6221031000293", "بصل طازج", 4, 1,
                      6.00m, 9.00m, 85.000m, 15.000m,
                      seedDate.AddDays(30), null, true,
                      seedDate, null, null, null, false },

                    { 30, "تفاح", "6221031000309", "تفاح أحمر مستورد", 4, 1,
                      25.00m, 35.00m, 40.000m, 10.000m,
                      seedDate.AddDays(15), null, true,
                      seedDate, null, null, null, false },

                    { 31, "برتقال", "6221031000316", "برتقال طازج", 4, 1,
                      10.00m, 15.00m, 60.000m, 10.000m,
                      seedDate.AddDays(15), null, true,
                      seedDate, null, null, null, false },

                    { 32, "لحم بقري مفروم 1 كجم", "6221031000323", "لحم بقري مفروم طازج", 5, 1,
                      180.00m, 220.00m, 15.000m, 3.000m,
                      seedDate.AddDays(3), null, true,
                      seedDate, null, null, null, false },

                    { 33, "لحم ضاني 1 كجم", "6221031000330", "لحم ضاني طازج", 5, 1,
                      220.00m, 270.00m, 10.000m, 3.000m,
                      seedDate.AddDays(3), null, true,
                      seedDate, null, null, null, false },

                    { 34, "سمك بلطي مجمد 1 كجم", "6221031000347", "سمك بلطي مجمد", 9, 1,
                      50.00m, 65.00m, 30.000m, 5.000m,
                      seedDate.AddMonths(6), null, true,
                      seedDate, null, null, null, false },

                    { 35, "خضار مجمد مشكل 400 جم", "6221031000354", "خليط خضار مجمد", 9, 8,
                      15.00m, 22.00m, 40.000m, 8.000m,
                      seedDate.AddMonths(8), null, true,
                      seedDate, null, null, null, false },

                    { 36, "كرواسون", "6221031000361", "كرواسون طازج بالزبدة", 6, 3,
                      3.00m, 5.00m, 60.000m, 10.000m,
                      seedDate.AddDays(3), null, true,
                      seedDate, null, null, null, false },

                    { 37, "توست", "6221031000378", "خبز توست شرائح", 6, 8,
                      12.00m, 16.00m, 40.000m, 10.000m,
                      seedDate.AddDays(7), null, true,
                      seedDate, null, null, null, false },

                    { 38, "مناديل ورقية", "6221031000385", "علبة مناديل ورقية", 7, 8,
                      8.00m, 12.00m, 70.000m, 15.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 39, "مبيض ملابس 1 لتر", "6221031000392", "مبيض ملابس كلور", 7, 4,
                      15.00m, 20.00m, 35.000m, 5.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 40, "معطر جو 300 مل", "6221031000408", "معطر جو رذاذ", 7, 5,
                      18.00m, 25.00m, 30.000m, 5.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 41, "حفاضات أطفال مقاس 3", "6221031000415", "حفاضات أطفال 20 قطعة", 10, 8,
                      60.00m, 80.00m, 25.000m, 5.000m,
                      null, null, true,
                      seedDate, null, null, null, false },

                    { 42, "لبن أطفال 400 جم", "6221031000422", "لبن بودرة للأطفال", 10, 8,
                      120.00m, 150.00m, 15.000m, 3.000m,
                      seedDate.AddMonths(12), null, true,
                      seedDate, null, null, null, false },

                    { 43, "صابون أطفال", "6221031000439", "صابون لطيف للأطفال", 10, 3,
                      8.00m, 12.00m, 30.000m, 5.000m,
                      null, null, true,
                      seedDate, null, null, null, false }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Delete Products first (FK depends on Categories & Units)
            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValues: new object[]
                {
                    1, 2, 3, 4, 5, 6, 7, 8, 9, 10,
                    11, 12, 13, 14, 15, 16, 17, 18, 19, 20,
                    21, 22, 23, 24, 25, 26, 27, 28, 29, 30,
                    31, 32, 33, 34, 35, 36, 37, 38, 39, 40,
                    41, 42, 43
                });

            migrationBuilder.DeleteData(
                table: "Categories",
                keyColumn: "Id",
                keyValues: new object[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 });

            migrationBuilder.DeleteData(
                table: "Units",
                keyColumn: "Id",
                keyValues: new object[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 });
        }
    }
}