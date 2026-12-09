// The published service worker: offline play and updates (§6.7). Publishing renames this file service-worker.js and adds
// a "Manifest version" line above, so every new build is a changed worker, which the browser then installs beside the
// running one.
//
// Install: every file of the app (service-worker-assets.js, written by publishing: the .NET files, the page, css, js, the
// sounds, both music tracks, the icons and the manifest; the missions are inside the app's assembly) is fetched into a
// cache named for this build. Then the worker waits: it is never swapped in by itself during a game. The page's title
// offers UPDATE, which posts "skip-waiting"; otherwise the browser swaps it in at the next fresh start of the app, when no
// page of the old build is open.
// Activate: older builds' caches are deleted.
// Fetch: from the cache first, then the network.

self.importScripts('./service-worker-assets.js');

const CACHE_PREFIX = 'nightpursuit-offline-';
const CACHE_NAME = CACHE_PREFIX + self.assetsManifest.version;

// The app's address (…/NightPursuit/ on GitHub Pages): the folder this worker was loaded from. Relative addresses are
// worked out from it, not from index.html's <base href>, so the Pages workflow's rewrite of that tag does not matter.
const BASE = new URL('./', self.location).href;

// Publishing also writes .br and .gz copies of some files; the asset list names only the files themselves, and these
// copies are never cached. The worker itself is fetched by the browser, not from the cache.
const NOT_CACHED = [/^service-worker\.js$/, /\.(br|gz)$/];
const ASSETS = self.assetsManifest.assets.filter(a => !NOT_CACHED.some(re => re.test(a.url)));
const ASSET_URLS = new Set(ASSETS.map(a => new URL(a.url, BASE).href));
const INDEX_URL = new URL('index.html', BASE).href;

self.addEventListener('install', event => event.waitUntil(install()));
self.addEventListener('activate', event => event.waitUntil(activate()));
self.addEventListener('fetch', event => {
    const request = event.request;
    if (request.method !== 'GET' || !request.url.startsWith(BASE)) return;   // the browser handles it as usual
    event.respondWith(fromCache(request));
});
self.addEventListener('message', event => {
    if (event.data === 'skip-waiting') self.skipWaiting();   // the title's UPDATE (js/main.js)
});

/**
 * Caches every file of this build, each checked against its hash, except index.html: the Pages workflow rewrites its
 * <base href> after publishing, so its hash in the list is not that of the file served. "no-cache" asks the server
 * whether a kept copy is still current, so a copy from an older build (GitHub Pages lets a browser keep a file for 10
 * minutes) is never cached under this build's name. If any file cannot be fetched, the install fails and the browser
 * tries again at a later visit; nothing half-cached is ever used.
 */
async function install() {
    const cache = await caches.open(CACHE_NAME);
    await cache.addAll(ASSETS.map(a => a.url === 'index.html'
        ? new Request(a.url, { cache: 'no-cache' })
        : new Request(a.url, { integrity: a.hash, cache: 'no-cache' })));
}

async function activate() {
    const names = await caches.keys();
    await Promise.all(names.filter(n => n.startsWith(CACHE_PREFIX) && n !== CACHE_NAME).map(n => caches.delete(n)));
}

/**
 * A page load (any address in the app that is not one of its files, such as ./?tilt=sim or ./?mission=…) gets the cached
 * index.html. The page's modules are imported with the build in their address (js/main.js?v=…, D238), so js/*.js is
 * matched without its query. Anything not in the cache goes to the network.
 */
async function fromCache(request) {
    const url = new URL(request.url);
    const cache = await caches.open(CACHE_NAME);
    let cached;
    if (request.mode === 'navigate' && !ASSET_URLS.has(url.href)) cached = await cache.match(INDEX_URL);
    else {
        const isModule = url.href.startsWith(BASE + 'js/') && url.pathname.endsWith('.js');
        cached = await cache.match(request, { ignoreSearch: isModule });
    }
    if (!cached) return fetch(request);
    const range = request.headers.get('range');
    return range ? partOf(cached, range) : cached;
}

/**
 * The music is played by <audio> elements, which ask for parts of the file ("Range: bytes=0-1" first). Safari plays
 * nothing when such a request gets the whole file back (200) instead of the part (206), so the part is cut from the
 * cached file here. A range that cannot be read gets the whole file; one outside the file gets 416.
 */
async function partOf(response, range) {
    const m = /^bytes=(\d*)-(\d*)$/.exec(range.trim());
    if (!m || (m[1] === '' && m[2] === '')) return response;
    const blob = await response.blob();
    const size = blob.size;
    let start, end;
    if (m[1] === '') {                       // the last n bytes
        start = Math.max(0, size - Number(m[2]));
        end = size - 1;
    } else {
        start = Number(m[1]);
        end = m[2] === '' ? size - 1 : Math.min(Number(m[2]), size - 1);
    }
    if (start >= size || start > end) {
        return new Response(null, { status: 416, statusText: 'Range Not Satisfiable', headers: { 'Content-Range': `bytes */${size}` } });
    }
    const headers = new Headers(response.headers);
    headers.set('Content-Range', `bytes ${start}-${end}/${size}`);
    headers.set('Content-Length', String(end - start + 1));
    return new Response(blob.slice(start, end + 1), { status: 206, statusText: 'Partial Content', headers });
}
