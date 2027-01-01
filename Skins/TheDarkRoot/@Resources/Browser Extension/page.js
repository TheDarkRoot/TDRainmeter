// Sayfadaki <video> öğesini ve tarayıcının ortam bilgisini okur; YouTube'un iç işlevlerine bağlı değildir.
(() => {
  if (window.__tdr) return;
  window.__tdr = true;
  const music = location.hostname === 'music.youtube.com';
  let port = null, bitti = false;

  const video = () => {
    const l = [...document.querySelectorAll('video')].filter(v => v.readyState > 0 || v.currentSrc);
    return l.find(v => !v.paused && !v.ended) || document.querySelector('video.html5-main-video') || l[0] || null;
  };
  const kapaklar = () => [...(navigator.mediaSession?.metadata?.artwork || [])];
  const kapak = () => {
    const l = kapaklar();
    if (l.length) return l.reduce((a, b) => (parseInt(b.sizes) || 0) > (parseInt(a.sizes) || 0) ? b : a).src;
    return document.querySelector('ytmusic-player-bar img')?.src || '';
  };
  const kimlik = () => {
    for (const k of kapaklar()) { const m = /ytimg\.com\/vi[^/]*\/([\w-]{11})\//.exec(k.src); if (m) return m[1]; }
    const u = new URL(location.href);
    const y = /^\/(?:shorts|live)\/([\w-]{11})/.exec(u.pathname);
    const v = y ? y[1] : u.pathname === '/watch' ? u.searchParams.get('v') : '';
    return /^[\w-]{11}$/.test(v || '') ? v : '';
  };
  const metin = s => document.querySelector(s)?.textContent.trim() || '';
  function durum() {
    const v = video(), m = navigator.mediaSession?.metadata;
    if (!v) return { state: 'STOPPED' };
    const baslik = m?.title || (music ? metin('ytmusic-player-bar .title') : metin('ytd-watch-metadata h1') || document.title.replace(/^\(\d+\)\s*/, '').replace(/ - YouTube$/, ''));
    return {
      surum: 2, player_name: music ? 'YouTube Music' : 'YouTube',
      title: baslik,
      artist: m?.artist || (music ? metin('ytmusic-player-bar .byline') : metin('ytd-watch-metadata ytd-channel-name a')),
      cover: kapak(), video: kimlik(),
      state: v.ended || !baslik ? 'STOPPED' : v.paused ? 'PAUSED' : 'PLAYING',
      position: Math.floor(v.currentTime || 0), duration: Number.isFinite(v.duration) ? Math.floor(v.duration) : 0
    };
  }
  const tikla = (...l) => { for (const s of l) { const e = document.querySelector(s); if (e) { e.click(); return; } } };
  function komut(k) {
    const v = video();
    if (k === 'playpause' && v) v.paused ? v.play() : v.pause();
    else if (k === 'next') tikla('ytmusic-player-bar .next-button', '.ytp-next-button');
    else if (k === 'previous') {
      if (music) tikla('ytmusic-player-bar .previous-button');
      else if (document.querySelector('.ytp-prev-button')?.offsetParent) tikla('.ytp-prev-button');
      else if (v) v.currentTime = 0;
    } else if (/^to \d+$/.test(k) && v && Number.isFinite(v.duration)) v.currentTime = Math.min(v.duration - 1, +k.slice(3));
    else if (/^seek \d+$/.test(k) && v && Number.isFinite(v.duration)) v.currentTime = v.duration * Math.min(100, +k.slice(5)) / 100;
    setTimeout(gonder, 150);
  }
  function baglan() {
    try {
      port = chrome.runtime.connect({ name: 'tdr' });
      port.onMessage.addListener(komut);
      port.onDisconnect.addListener(() => { port = null; });
    } catch { bitti = true; }   // uzantı güncellendi; yeni sürüm bu sayfaya kendisi yüklenir
  }
  function gonder() {
    if (bitti) return;
    if (!port) baglan();
    try { port?.postMessage(durum()); } catch { port = null; }
  }
  for (const o of ['play', 'pause', 'seeked', 'loadedmetadata']) document.addEventListener(o, () => setTimeout(gonder, 60), true);
  setInterval(gonder, 1000);
  gonder();
})();
