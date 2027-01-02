'use strict';
const $ = id => document.getElementById(id);
const API = 'https://api.spotify.com/v1';

// ------------------------------------------------------------- puente con AutoCAD
const host = window.chrome.webview;
const waiting = new Map();
let seq = 0;
const post = (type, value) => host.postMessage({ type, value });
const ask = (type, value) => new Promise((ok, fail) => {
  const id = ++seq;
  waiting.set(id, { ok, fail });
  host.postMessage({ type, id, value });
});
host.addEventListener('message', ({ data: m }) => {
  if (m.type === 'reply') {
    const w = waiting.get(m.id);
    waiting.delete(m.id);
    if (!w) return;
    if (m.error) w.fail(Object.assign(new Error(m.error), { login: m.login, canceled: m.canceled }));
    else w.ok(m.result);
  } else if (m.type === 'theme') setTheme(m.dark);
  else if (m.type === 'command') {
    if (m.cmd === 'toggle') toggle();
    else if (m.cmd === 'next') skip('next');
    else if (m.cmd === 'prev') skip('previous');
    else if (m.cmd === 'logout') endSession('Sesión cerrada.');
    else if (m.cmd === 'like' && state) $('like').onclick();
    else if (m.cmd === 'repeat') $('repeat').onclick();
    else if (m.cmd === 'mute') toggleMute();
    else if (m.cmd === 'volume') setVolume(m.value);
    else if (m.cmd === 'seek' && state) seekTo(Math.round(m.value));
  }
});
const setTheme = dark => document.documentElement.classList.toggle('light', !dark);

// ------------------------------------------------------------------ utilidades
const ICONS = {
  play: 'M7 4v16l13-8z', pause: 'M6 4h4v16H6zM14 4h4v16h-4z',
  next: 'M5 5v14l10-7zM16 5h3v14h-3z', prev: 'M19 5v14L9 12zM5 5h3v14H5z',
  shuffle: 'M16 4l5 4-5 4V9.5h-1.6L7.8 18H3v-2.5h3.6L13.2 7H16zM3 7h4.8l2 2.6-1.6 2L6.6 9.5H3zM16 13l5 4-5 4v-2.5h-2.8l-2-2.6 1.6-2 1.6 2.1H16z',
  repeat: 'M7 7h10V4l5 4.5L17 13v-3.5H7V13H4.5V9.5A2.5 2.5 0 0 1 7 7zM17 17H7v3l-5-4.5L7 11v3.5h10V11h2.5v3.5A2.5 2.5 0 0 1 17 17z',
  heart: 'M12 20.5 4.2 13A5 5 0 0 1 12 6.7 5 5 0 0 1 19.8 13z',
  back: 'M15 4 7 12l8 8 1.8-1.8L10.6 12l6.2-6.2z',
  volume: 'M4 9v6h4l5 5V4L8 9zM15.5 8v8a4.5 4.5 0 0 0 0-8z',
  add: 'M3 5h13v2H3zM3 10h13v2H3zM3 15h8v2H3zM17 13h2v3h3v2h-3v3h-2v-3h-3v-2h3z',
  note: 'M12 3v10.6A4 4 0 1 0 14 17V7h4V3z',
  exit: 'M4 3h9v3H7v12h6v3H4zM15 7l6 5-6 5v-3.5H9v-3h6z',
};
function icon(name) {
  const s = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  s.setAttribute('viewBox', '0 0 24 24');
  s.setAttribute('aria-hidden', 'true');
  const p = document.createElementNS(s.namespaceURI, 'path');
  p.setAttribute('d', ICONS[name]);
  s.append(p);
  return s;
}
function el(tag, cls, text) {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text != null) e.textContent = text;
  if (tag === 'button') e.type = 'button';
  return e;
}
const time = ms => { const s = Math.max(0, Math.floor(ms / 1000)); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0'); };
const image = (imgs, size) => {
  const ok = (imgs || []).filter(i => i && /^https:/.test(i.url));
  return (ok.filter(i => (i.width || 999) >= size).sort((a, b) => (a.width || 999) - (b.width || 999))[0] || ok[0])?.url;
};
function art(node, url) {
  node.replaceChildren(...(url ? [] : [icon('note')]));
  node.style.backgroundImage = url ? `url("${encodeURI(decodeURI(url))}")` : '';
}
const names = list => (list || []).map(a => a.name).join(', ');
const sleep = ms => new Promise(r => setTimeout(r, ms));

let noticeTimer;
function notice(text, label, action) {
  clearTimeout(noticeTimer);
  $('notice').hidden = !text;
  $('notice').firstElementChild.textContent = text || '';
  const b = $('notice').lastElementChild;
  b.hidden = !label;
  b.textContent = label || '';
  b.onclick = action || null;
  if (text && !label) noticeTimer = setTimeout(() => notice(''), 6000);
}

// ------------------------------------------------------------------ Spotify API
let cached = null;
async function getToken(rejected) {
  if (!rejected && cached && cached.expires > Date.now() + 120000) return cached.token;
  try { cached = await ask('token', rejected || ''); }
  catch (e) { if (e.login) endSession(e.message); throw e; }
  return cached.token;
}
class ApiError extends Error { constructor(status, message) { super(message); this.status = status; } }

async function api(method, path, { query, body } = {}) {
  const url = API + path + (query ? '?' + new URLSearchParams(query) : '');
  let token = await getToken();
  for (let attempt = 0; ; attempt++) {
    let r;
    try {
      r = await fetch(url, {
        method,
        headers: { Authorization: 'Bearer ' + token, ...(body && { 'Content-Type': 'application/json' }) },
        body: body && JSON.stringify(body),
      });
    } catch { throw new ApiError(0, 'No hay conexión con Spotify. Revisa tu internet.'); }
    if (r.status === 401 && attempt === 0) { token = await getToken(token); continue; }
    if (r.status === 429 && attempt === 0) {
      const wait = Number(r.headers.get('Retry-After')) || 2;
      if (wait <= 5) { await sleep(wait * 1000); continue; }
    }
    const text = await r.text();
    let data = null;
    try { data = text ? JSON.parse(text) : null; } catch { /* algunas órdenes responden sin JSON */ }
    if (r.ok) return data;
    const detail = data?.error?.message || '';
    if (r.status === 429) throw new ApiError(429, 'Spotify pide esperar un momento. Inténtalo en unos minutos.');
    if (r.status === 403 && /premium/i.test(detail)) throw new ApiError(403, 'Spotify indica que esta cuenta no tiene Premium.');
    if (r.status === 403 && /not registered|user/i.test(detail)) throw new ApiError(403, 'Tu cuenta no está autorizada en la app de Spotify. Añádela en User Management.');
    throw new ApiError(r.status, 'Spotify no aceptó la petición (' + r.status + (detail ? ': ' + detail : '') + ').');
  }
}
const run = async fn => { try { return await fn(); } catch (e) { if (!e.login) notice(e.message); } };

// ------------------------------------------------------------------ reproductor
let player, deviceId, state, stateAt = 0, liked = false, seeking = false, config = {};
const store = {
  get volume() { try { const v = parseFloat(localStorage.volume); return v >= 0 && v <= 1 ? v : 0.6; } catch { return 0.6; } },
  set volume(v) { try { localStorage.volume = v; } catch { /* sin almacenamiento */ } },
};

function startPlayer() {
  if (player) return;
  const make = () => {
    player = new Spotify.Player({
      name: config.device + ' (panel)',
      volume: store.volume,
      getOAuthToken: cb => { getToken().then(cb, () => { }); },
    });
    player.addListener('ready', async ({ device_id }) => {
      deviceId = device_id;
      post('playerReady');
      notice('');
      const now = await api('GET', '/me/player').catch(() => null);
      if (now?.is_playing && now.device?.id !== deviceId && !state)
        notice('Sonando en ' + (now.device?.name || 'otro dispositivo') + '.', 'Escuchar aquí', () => run(bringHere));
    });
    player.addListener('not_ready', () => { deviceId = null; post('playerLost'); notice('Se perdió la conexión con Spotify. Reconectando…'); });
    player.addListener('player_state_changed', onState);
    player.addListener('autoplay_failed', () => notice('Pulsa reproducir para empezar.'));
    player.addListener('initialization_error', () => notice('Este equipo no permite reproducir audio protegido en WebView2. Actualiza Microsoft Edge.', 'Ocultar', () => notice('')));
    player.addListener('authentication_error', () => {
      cached = null;
      notice('Spotify rechazó la sesión.', 'Conectar de nuevo', () => { ask('logout').finally(() => endSession('')); });
    });
    player.addListener('account_error', () => notice('El reproductor necesita Spotify Premium en esta cuenta.', 'Ocultar', () => notice('')));
    player.addListener('playback_error', () => notice('No se pudo reproducir esta canción.'));
    player.connect();
  };
  if (window.Spotify) return make();
  window.onSpotifyWebPlaybackSDKReady = make;
  const s = document.createElement('script');
  s.src = 'https://sdk.scdn.co/spotify-player.js';
  s.onerror = () => { s.remove(); notice('No se pudo cargar el reproductor de Spotify.', 'Reintentar', () => { notice(''); startPlayer(); }); };
  document.head.append(s);
}

function onState(s) {
  const before = state?.track_window?.current_track?.uri;
  state = s;
  stateAt = performance.now();
  const track = s?.track_window?.current_track;
  if (track && track.uri !== before) {
    liked = false;
    notice('');
    run(() => checkLike(track.uri));
    if (tab === 'queue') setTimeout(() => tab === 'queue' && open(queueView), 700);
  }
  render();
}

async function checkLike(uri) {
  const r = await api('GET', '/me/library/contains', { query: { uris: uri } });
  if (state?.track_window?.current_track?.uri === uri) { liked = !!r?.[0]; render(); }
}

const position = () => !state ? 0 : Math.min(state.duration, state.position + (state.paused ? 0 : performance.now() - stateAt));

function render() {
  const t = state?.track_window?.current_track;
  $('title').textContent = t?.name || 'Nada en reproducción';
  $('title').title = t?.name || '';
  $('artist').textContent = t ? names(t.artists) : 'Elige una canción de tu biblioteca';
  art($('cover'), image(t?.album?.images, 64));
  $('cover').disabled = $('like').disabled = $('seek').disabled = !t;
  const playing = !!state && !state.paused;
  $('toggle').replaceChildren(icon(playing ? 'pause' : 'play'));
  $('toggle').title = playing ? 'Pausar' : 'Reproducir';
  $('toggle').setAttribute('aria-label', $('toggle').title);
  $('like').setAttribute('aria-pressed', liked);
  $('like').title = liked ? 'Quitar de Tus me gusta' : 'Guardar en Tus me gusta';
  $('like').setAttribute('aria-label', $('like').title);
  $('shuffle').setAttribute('aria-pressed', !!state?.shuffle);
  const rep = state?.repeat_mode || 0;
  $('repeat').setAttribute('aria-pressed', rep > 0);
  $('repeat').classList.toggle('one', rep === 2);
  $('repeat').title = ['Repetir: no', 'Repetir: toda la lista', 'Repetir: esta canción'][rep];
  $('repeat').setAttribute('aria-label', $('repeat').title);
  for (const r of document.querySelectorAll('.row[data-uri]')) r.classList.toggle('on', !!t && isCurrent(r.dataset.uri, t));
  tick();
  pushState();
}
const isCurrent = (uri, t) => uri === t.uri || uri === t.linked_from?.uri;
// Lo que muestra el minirreproductor de la cinta.
let muted = false;
function pushState() {
  const t = state?.track_window?.current_track;
  post('state', {
    active: !!t, playing: !!t && !state.paused, liked, muted, repeat: state?.repeat_mode || 0, volume: store.volume,
    position: position(), duration: state?.duration || 0,
    title: t?.name || 'Spotify', artist: t ? names(t.artists) : '', cover: image(t?.album?.images, 128) || '',
    status: t ? (config.device || 'AutoCAD') + ' (panel)' : !$('app').hidden ? 'Nada en reproducción' : 'Conecta tu cuenta en el panel',
  });
}
function setVolume(v) {
  v = Math.min(1, Math.max(0, v));
  muted = false;
  store.volume = v;
  $('volume').value = v * 100;
  fill($('volume'));
  player?.setVolume(v);
  pushState();
}
function toggleMute() {
  muted = !muted;
  player?.setVolume(muted ? 0 : store.volume);
  $('volume').value = muted ? 0 : store.volume * 100;
  fill($('volume'));
  pushState();
}
async function seekTo(ms) {
  state = { ...state, position: ms };
  stateAt = performance.now();
  tick();
  await run(() => player.seek(ms));
}
function fill(range) { range.style.setProperty('--v', (range.value - range.min) / (range.max - range.min) * 100 + '%'); }
function tick() {
  const d = state?.duration || 0;
  if (!seeking) { $('seek').value = d ? position() / d * 1000 : 0; $('pos').textContent = time(position()); }
  $('dur').textContent = time(d);
  fill($('seek'));
}
setInterval(() => { if (state && !state.paused && !document.hidden) tick(); }, 500);

function needDevice() {
  if (!deviceId) throw new Error('El reproductor todavía se está conectando. Espera unos segundos.');
  return deviceId;
}
const bringHere = () => api('PUT', '/me/player', { body: { device_ids: [needDevice()], play: true } });

const toggle = () => run(async () => {
  player?.activateElement?.();
  if (state) return player.togglePlay();
  try { await bringHere(); }
  catch (e) { throw e.status === 404 || e.status === 403 ? new Error('Elige una canción para empezar.') : e; }
});
const skip = dir => run(() => state
  ? (dir === 'next' ? player.nextTrack() : player.previousTrack())
  : api('POST', '/me/player/' + dir, { query: { device_id: needDevice() } }));
const play = body => run(async () => {
  player?.activateElement?.();
  await api('PUT', '/me/player/play', { query: { device_id: needDevice() }, body });
});

// ---------------------------------------------------------------------- vistas
// Una vista: { title, context, load(offset) -> { items, next, extra } }
let tab = 'library', stack = [], libKind = 'playlists', searchKind = 'track', loadId = 0;
const item = (o, kind, sub) => o && { kind, id: o.id, uri: o.uri, name: o.name || 'Sin título', sub, img: image(o.images, 36) };
const track = t => t && t.uri && {
  kind: 'track', uri: t.uri, name: t.name || 'Sin título', sub: t.artists ? names(t.artists) : t.show?.name || '',
  img: image(t.album?.images || t.images, 36), ms: t.duration_ms, off: t.is_local || t.is_playable === false,
};
const page = (r, map, offset) => ({
  items: (r?.items || []).map((x, i) => { const v = map(x); return v && { ...v, index: offset + i }; }).filter(Boolean),
  next: r?.next ? offset + r.items.length : null,
});

const likedView = {
  title: 'Tus me gusta',
  load: async o => page(await api('GET', '/me/tracks', { query: { limit: 50, offset: o } }), x => track(x.track), o),
};
const recentView = {
  title: 'Escuchado recientemente',
  load: async () => {
    const seen = new Set();
    const r = await api('GET', '/me/player/recently-played', { query: { limit: 50 } });
    return page({ items: (r?.items || []).filter(x => x.track && !seen.has(x.track.uri) && seen.add(x.track.uri)) }, x => track(x.track), 0);
  },
};
const playlistView = p => ({
  title: p.name, context: p.uri,
  load: async o => {
    try {
      return page(await api('GET', `/playlists/${p.id}/items`, { query: { limit: 50, offset: o } }), x => track(x.item || x.track), o);
    } catch (e) {
      if (e.status === 403 || e.status === 404) return { items: [], next: null, empty: 'Spotify no deja ver las canciones de esta lista, pero puedes reproducirla.' };
      throw e;
    }
  },
});
const albumView = a => ({
  title: a.name, context: a.uri,
  load: async o => page(await api('GET', `/albums/${a.id}/tracks`, { query: { limit: 50, offset: o } }), x => { const t = track(x); return t && { ...t, img: a.img }; }, o),
});
const artistView = a => ({
  title: a.name, context: a.uri,
  load: async o => page(await api('GET', `/artists/${a.id}/albums`, { query: { limit: 10, offset: o, include_groups: 'album,single' } }), x => item(x, 'album', (x.release_date || '').slice(0, 4)), o),
});
const queueView = {
  load: async () => ({
    items: ((await api('GET', '/me/player/queue'))?.queue || []).map(track).filter(Boolean).map(t => ({ ...t, queued: true })),
    next: null, empty: 'La cola está vacía.',
  }),
};
const libraryView = {
  load: async o => {
    if (libKind === 'albums')
      return { ...page(await api('GET', '/me/albums', { query: { limit: 50, offset: o } }), x => item(x.album, 'album', names(x.album?.artists)), o), empty: 'No tienes álbumes guardados.' };
    const p = page(await api('GET', '/me/playlists', { query: { limit: 50, offset: o } }), x => item(x, 'playlist', 'Lista de ' + (x?.owner?.display_name || 'Spotify')), o);
    if (o === 0) p.items.unshift(
      { kind: 'view', view: likedView, name: likedView.title, sub: 'Canciones guardadas', glyph: 'heart' },
      { kind: 'view', view: recentView, name: recentView.title, sub: 'Últimas canciones', glyph: 'repeat' });
    return p;
  },
};
const searchView = {
  load: async o => {
    const q = $('q').value.trim();
    if (!q) return { items: [], next: null, empty: 'Escribe para buscar en Spotify.' };
    const r = (await api('GET', '/search', { query: { q, type: searchKind, limit: 10, offset: o } }))?.[searchKind + 's'];
    const map = { track, album: x => item(x, 'album', names(x?.artists)), artist: x => item(x, 'artist', 'Artista'), playlist: x => item(x, 'playlist', 'Lista de ' + (x?.owner?.display_name || 'Spotify')) }[searchKind];
    return { ...page(r, map, o), empty: 'Sin resultados para «' + q + '».' };
  },
};

const current = () => stack[stack.length - 1] || { library: libraryView, search: searchView, queue: queueView }[tab];
const opened = { items: [], view: null };

function chips(list, value, pick) {
  $('chips').replaceChildren(...list.map(([k, label]) => {
    const b = el('button', '', label);
    b.setAttribute('aria-pressed', k === value);
    b.onclick = () => pick(k);
    return b;
  }));
}
function show(name) { tab = name; stack = []; refresh(); }
function refresh() {
  for (const b of document.querySelectorAll('[data-tab]')) b.setAttribute('aria-current', b.dataset.tab === tab);
  const deep = stack.length > 0;
  $('searchBar').hidden = tab !== 'search' || deep;
  $('viewHead').hidden = !deep;
  if (deep || tab === 'queue') $('chips').replaceChildren();
  else if (tab === 'library') chips([['playlists', 'Listas'], ['albums', 'Álbumes']], libKind, k => { libKind = k; refresh(); });
  else chips([['track', 'Canciones'], ['playlist', 'Listas'], ['album', 'Álbumes'], ['artist', 'Artistas']], searchKind, k => { searchKind = k; refresh(); });
  $('viewTitle').textContent = $('viewTitle').title = deep ? current().title : '';
  open(current());
}

async function open(view, offset = 0) {
  const mine = ++loadId;
  const list = $('list');
  if (offset === 0 && opened.view !== view) list.replaceChildren(el('p', 'msg', 'Cargando…'));
  list.querySelector('.more')?.setAttribute('disabled', '');
  let r;
  try { r = await view.load(offset); }
  catch (e) {
    if (mine !== loadId || e.login) return;
    const box = el('div', 'msg', e.message + ' ');
    const b = el('button', 'link', 'Reintentar');
    b.onclick = () => { box.remove(); open(view, offset); };
    box.append(b);
    if (offset === 0) list.replaceChildren(); else list.querySelector('.more')?.remove();
    list.append(box);
    opened.view = null;
    return;
  }
  if (mine !== loadId) return; // llegó una respuesta antigua
  if (offset === 0) { opened.items = []; list.replaceChildren(); if (opened.view !== view) list.scrollTop = 0; }
  opened.view = view;
  list.querySelector('.more')?.remove();
  const start = opened.items.length;
  opened.items.push(...r.items);
  list.append(...r.items.map((x, i) => row(x, start + i, view)));
  if (!opened.items.length) list.append(el('p', 'msg', r.empty || 'No hay nada aquí todavía.'));
  if (r.next != null) {
    const b = el('button', 'link more', 'Cargar más');
    b.onclick = () => open(view, r.next);
    list.append(b);
  }
  $('playAll').hidden = !view.context && !opened.items.some(x => x.kind === 'track' && !x.off);
  render();
}

function row(x, i, view) {
  const r = el('div', 'row');
  const b = el('button', 'main');
  const a = el('div', 'art');
  if (x.glyph) a.append(icon(x.glyph)); else art(a, x.img);
  const txt = el('div', 'txt');
  txt.append(el('b', '', x.name), el('span', '', x.sub));
  b.title = x.sub ? x.name + '\n' + x.sub : x.name;
  b.append(a, txt);
  r.append(b);
  if (x.kind === 'track') {
    r.dataset.uri = x.uri;
    b.append(el('span', 't', time(x.ms || 0)));
    b.disabled = !!x.off;
    if (x.off) b.title += '\nNo disponible para reproducir aquí';
    b.onclick = () => playFrom(view, i);
    if (!x.off && !x.queued) {
      const add = el('button', 'icon');
      add.title = 'Añadir a la cola';
      add.setAttribute('aria-label', 'Añadir a la cola: ' + x.name);
      add.append(icon('add'));
      add.onclick = () => run(async () => {
        await api('POST', '/me/player/queue', { query: { uri: x.uri, device_id: needDevice() } });
        notice('Añadida a la cola: ' + x.name);
      });
      r.append(add);
    }
  } else b.onclick = () => { stack.push(x.view || { playlist: playlistView, album: albumView, artist: artistView }[x.kind](x)); refresh(); };
  return r;
}

function playFrom(view, i) {
  const x = opened.items[i];
  if (view.context) return play({ context_uri: view.context, offset: { position: x.index } });
  const uris = opened.items.slice(i).filter(t => t.kind === 'track' && !t.off).slice(0, 100).map(t => t.uri);
  return play({ uris });
}

// --------------------------------------------------------------------- sesión
function gate(id) { for (const s of ['setup', 'login', 'app']) $(s).hidden = s !== id; }
function endSession(message) {
  player?.disconnect();
  player = deviceId = state = cached = null;
  liked = false;
  opened.view = null;
  opened.items = [];
  post('playerLost');
  $('loginErr').textContent = message || '';
  loginBusy(false);
  gate(config.clientId ? 'login' : 'setup');
  render();
}
let busy = false;
function loginBusy(on) {
  busy = on;
  $('loginBtn').textContent = on ? 'Cancelar' : 'Conectar con Spotify';
  $('loginText').textContent = on
    ? 'Termina de iniciar sesión en tu navegador. Esta ventana seguirá sola.'
    : 'Se abrirá tu navegador para que inicies sesión en Spotify. El plugin nunca ve tu contraseña.';
}
function enter() { gate('app'); notice(''); render(); show('library'); startPlayer(); }

$('openDash').onclick = () => post('open', 'https://developer.spotify.com/dashboard');
$('copyRedirect').onclick = () => { post('copy', config.redirect); $('copyRedirect').textContent = 'Copiado'; };
$('clientForm').onsubmit = async e => {
  e.preventDefault();
  $('setupErr').textContent = '';
  const id = $('clientId').value.trim();
  try { await ask('clientId', id); config.clientId = id; $('loginErr').textContent = ''; gate('login'); }
  catch (x) { $('setupErr').textContent = x.message; }
};
$('changeId').onclick = () => { if (busy) post('cancelLogin'); $('clientId').value = config.clientId || ''; gate('setup'); };
$('loginBtn').onclick = async () => {
  if (busy) return post('cancelLogin');
  $('loginErr').textContent = '';
  loginBusy(true);
  try { await ask('login'); loginBusy(false); enter(); }
  catch (e) { loginBusy(false); $('loginErr').textContent = e.canceled ? 'No se completó el inicio de sesión.' : e.message; }
};
$('logout').onclick = () => notice('¿Cerrar la sesión de Spotify?', 'Cerrar sesión', () => { notice(''); ask('logout').finally(() => endSession('')); });

// ------------------------------------------------------------------- controles
for (const b of document.querySelectorAll('[data-tab]')) b.onclick = () => show(b.dataset.tab);
$('back').onclick = () => { stack.pop(); refresh(); };
$('playAll').onclick = () => {
  const v = current();
  if (v.context) return play({ context_uri: v.context });
  const i = opened.items.findIndex(x => x.kind === 'track' && !x.off);
  if (i >= 0) playFrom(v, i);
};
let typingTimer;
$('q').oninput = () => { clearTimeout(typingTimer); typingTimer = setTimeout(() => { if (tab === 'search' && !stack.length) open(searchView); }, 400); };
$('toggle').onclick = toggle;
$('next').onclick = () => skip('next');
$('prev').onclick = () => skip('previous');
$('shuffle').onclick = () => run(() => api('PUT', '/me/player/shuffle', { query: { state: !state?.shuffle, device_id: needDevice() } }));
$('repeat').onclick = () => run(() => api('PUT', '/me/player/repeat', { query: { state: ['context', 'track', 'off'][state?.repeat_mode || 0], device_id: needDevice() } }));
$('like').onclick = () => run(async () => {
  const uri = state.track_window.current_track.uri, was = liked;
  await api(was ? 'DELETE' : 'PUT', '/me/library', { query: { uris: uri } });
  if (state?.track_window?.current_track?.uri === uri) { liked = !was; render(); }
});
$('cover').onclick = () => {
  const [, kind, id] = (state?.track_window?.current_track?.uri || '').split(':');
  if (id) post('open', `https://open.spotify.com/${kind}/${id}`);
};
$('seek').oninput = () => { seeking = true; $('pos').textContent = time($('seek').value / 1000 * (state?.duration || 0)); fill($('seek')); };
$('seek').onchange = async () => {
  const ms = Math.round($('seek').value / 1000 * (state?.duration || 0));
  if (state) { await seekTo(ms); pushState(); }
  seeking = false;
};
$('volume').oninput = () => setVolume($('volume').value / 100);

// Foco: mientras se escribe, el teclado se queda aquí; tras un clic vuelve al dibujo.
const isField = e => e instanceof HTMLInputElement && e.type !== 'range';
document.addEventListener('focusin', e => { if (isField(e.target)) post('typing', true); });
document.addEventListener('focusout', e => { if (isField(e.target)) post('typing', false); });
document.addEventListener('click', e => { if (e.detail > 0 && !isField(e.target) && !$('app').hidden && !isField(document.activeElement)) post('release'); });

// ---------------------------------------------------------------------- inicio
for (const [id, n] of Object.entries({ back: 'back', logout: 'exit', like: 'heart', shuffle: 'shuffle', prev: 'prev', next: 'next', repeat: 'repeat', volIcon: 'volume' })) $(id).append(icon(n));
$('volume').value = store.volume * 100;
fill($('volume'));
render();
ask('init').then(c => {
  config = c;
  setTheme(c.dark);
  $('redirect').textContent = c.redirect;
  if (!c.clientId) gate('setup');
  else if (!c.session) gate('login');
  else enter();
}, e => { document.body.textContent = e.message; });
