// The browser side of the YPool client (imported by BrowserInterop.cs).

let audio = null;
const sounds = new Map();
const playing = new Map();

// Browsers only let audio start after the user has interacted with the page.
function context() {
  audio ??= new AudioContext();

  if (audio.state === 'suspended') {
    audio.resume();
  }

  return audio;
}

for (const event of ['pointerdown', 'keydown']) {
  document.addEventListener(event, () => audio?.resume(), { capture: true });
}

export function setTitle(title) {
  document.title = title;
}

export function registerSound(key, samples, sampleRate) {
  const bytes = samples.slice();
  const pcm = new Int16Array(bytes.buffer, bytes.byteOffset, bytes.byteLength / 2);
  const buffer = context().createBuffer(1, pcm.length, sampleRate);
  const channel = buffer.getChannelData(0);

  for (let i = 0; i < pcm.length; i++) {
    channel[i] = pcm[i] / 32768;
  }

  sounds.set(key, buffer);
}

export function playSound(key) {
  const buffer = sounds.get(key);

  if (!buffer) {
    return;
  }

  const audioContext = context();
  playing.get(key)?.stop();

  const source = audioContext.createBufferSource();
  source.buffer = buffer;
  source.connect(audioContext.destination);
  source.onended = () => {
    if (playing.get(key) === source) {
      playing.delete(key);
    }
  };
  playing.set(key, source);
  source.start();
}

export function getSetting(key) {
  try {
    return localStorage.getItem(`ypool.${key}`);
  } catch {
    return null;
  }
}

export function setSetting(key, value) {
  try {
    localStorage.setItem(`ypool.${key}`, value);
  } catch {
    // Storage is off (private browsing): the setting lasts until the page closes.
  }
}

export function openUrl(url) {
  window.open(url, '_blank', 'noopener');
}

export function download(name, contentType, data) {
  const blob = new Blob([data.slice()], { type: contentType });
  const link = document.createElement('a');
  link.href = URL.createObjectURL(blob);
  link.download = name;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(link.href), 60000);
}

export function reload() {
  location.reload();
}

// ---- small touch screens ----

// The page fills the screen on the next tap while this is on (browsers only allow it in answer to the user).
let wantFullscreen = false;

export function isTouchScreen() {
  return navigator.maxTouchPoints > 0 && matchMedia('(pointer: coarse)').matches;
}

export function canFullscreen() {
  return typeof document.documentElement.requestFullscreen === 'function'
    && !matchMedia('(display-mode: fullscreen), (display-mode: standalone)').matches;
}

export function isFullscreen() {
  return document.fullscreenElement != null;
}

export function setFullscreen(on) {
  wantFullscreen = on && canFullscreen();

  if (!on && document.fullscreenElement) {
    document.exitFullscreen().catch(() => {});
  }
}

document.addEventListener('pointerup', () => {
  if (!wantFullscreen || document.fullscreenElement) {
    return;
  }

  document.documentElement.requestFullscreen({ navigationUI: 'hide' })
    // A table is wider than it's tall: turn the screen sideways where the browser allows it.
    .then(() => screen.orientation?.lock?.('landscape'))
    .catch(() => {});
}, { capture: true });

// Leaving full screen (the back gesture, say) is the user's choice: it's not asked for again until they ask.
document.addEventListener('fullscreenchange', () => {
  if (!document.fullscreenElement) {
    wantFullscreen = false;
  }
});
