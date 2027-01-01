// Açık YouTube sekmelerinden çalanı seçer ve yalnızca bu bilgisayardaki panele (127.0.0.1:8974) iletir.
const sekme = new Map();   // port -> { d: durum, an: son çalma anı }
let ws = null, son = '', dene = 0;

function baglan() {
  if (ws || Date.now() < dene) return;
  dene = Date.now() + 3000;
  ws = new WebSocket('ws://127.0.0.1:8974/tdr');
  ws.onopen = () => { son = ''; gonder(); };
  ws.onmessage = e => { const s = secili(); if (s && typeof e.data === 'string') s.postMessage(e.data); };
  ws.onclose = ws.onerror = () => { ws = null; };
}
function secili() {
  let en = null, p = null;
  for (const [k, v] of sekme) {
    if (!v.d.title || v.d.state === 'STOPPED') continue;
    const puan = (v.d.state === 'PLAYING' ? 1e15 : 0) + v.an;
    if (en === null || puan > en) { en = puan; p = k; }
  }
  return p;
}
function gonder() {
  const p = secili(), m = JSON.stringify(p ? sekme.get(p).d : { state: 'STOPPED' });
  if (ws?.readyState === 1 && m !== son) { son = m; ws.send(m); }
}
chrome.runtime.onConnect.addListener(p => {
  sekme.set(p, { d: {}, an: 0 });
  p.onMessage.addListener(d => {
    const e = sekme.get(p) || { d: {}, an: 0 };
    if (d.state === 'PLAYING' && e.d.state !== 'PLAYING') e.an = Date.now();
    e.d = d; sekme.set(p, e);
    baglan(); gonder();
  });
  p.onDisconnect.addListener(() => { sekme.delete(p); gonder(); });
});
// Uzantı yüklendiğinde zaten açık olan YouTube sekmelerine de girer; sayfayı yenilemek gerekmez.
chrome.runtime.onInstalled.addListener(async () => {
  for (const t of await chrome.tabs.query({ url: ['https://www.youtube.com/*', 'https://music.youtube.com/*'] }))
    chrome.scripting.executeScript({ target: { tabId: t.id }, files: ['page.js'] }).catch(() => {});
});
