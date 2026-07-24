// Rawaj service worker
//
// IMPORTANT: This app shows live store data (prices, stock, invoices, cash box...).
// The service worker intentionally does NOT cache pages or API/data responses - only
// truly static assets (css/js/fonts/icons) get cached, purely to make repeat loads a
// little faster. Everything else always goes to the network so the numbers on screen
// are never stale. Its main purpose is satisfying "installability" so the browser lets
// the user add Rawaj to their home screen as an app.

const CACHE_NAME = 'rawaj-static-v1';
const STATIC_ASSET_PATTERN = /\.(css|js|woff2?|ttf|png|jpg|jpeg|svg|ico)$/i;

self.addEventListener('install', (event) => {
    self.skipWaiting();
});

self.addEventListener('activate', (event) => {
    event.waitUntil(
        caches.keys().then((keys) =>
            Promise.all(keys.filter((key) => key !== CACHE_NAME).map((key) => caches.delete(key)))
        )
    );
    self.clients.claim();
});

self.addEventListener('fetch', (event) => {
    const { request } = event;

    // Only ever intervene for same-origin GET requests to static files.
    // Page navigations, POST/forms, and any API/data calls always go straight to the
    // network untouched - this is what keeps live store data from ever going stale.
    if (request.method !== 'GET' || !STATIC_ASSET_PATTERN.test(new URL(request.url).pathname)) {
        return;
    }

    event.respondWith(
        caches.open(CACHE_NAME).then((cache) =>
            cache.match(request).then((cached) => {
                const networkFetch = fetch(request)
                    .then((response) => {
                        if (response.ok) cache.put(request, response.clone());
                        return response;
                    })
                    .catch(() => cached);

                // Serve from cache instantly if we have it, refresh in the background.
                return cached || networkFetch;
            })
        )
    );
});
