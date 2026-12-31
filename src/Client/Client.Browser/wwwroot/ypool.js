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

// In a rated game the browser asks before the page goes, in its own words. Only then: a page that listens for this may
// not be kept for the back button.
function askFirst(event) {
  event.preventDefault();
  event.returnValue = true; // older browsers
}

export function askBeforeLeaving(on) {
  if (on) {
    addEventListener('beforeunload', askFirst);
  } else {
    removeEventListener('beforeunload', askFirst);
  }
}

// ---- small touch screens ----

// The page fills the screen at every tap that finds it not filling it, while this is on (browsers only allow it in
// answer to the user). Only leaving it from the menu turns it off: a phone drops full screen by itself at times.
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

// A table is wider than it's tall: the screen turns sideways for it, where the browser allows that (only in full screen).
let sideways = false;

async function turnScreen() {
  if (sideways) {
    await screen.orientation?.lock?.('landscape');
  } else {
    screen.orientation?.unlock?.();
  }
}

export function setSideways(on) {
  sideways = on;

  if (document.fullscreenElement) {
    turnScreen().catch(() => {});
  }
}

function requestFullscreen() {
  return document.documentElement.requestFullscreen({ navigationUI: 'hide' })
    .then(turnScreen)
    .catch(() => {});
}

// Called while answering a tap (the menu): fills the screen at once. Already filling it, the browser may still have
// brought its bars back over the page (Android does, after the keyboard or a swipe from the edge): leaving and
// entering again hides them.
export function enterFullscreen() {
  wantFullscreen = canFullscreen();

  if (!wantFullscreen) {
    return;
  }

  if (document.fullscreenElement) {
    document.exitFullscreen().then(requestFullscreen, requestFullscreen);
  } else {
    requestFullscreen();
  }
}

export function leaveFullscreen() {
  wantFullscreen = false;

  if (document.fullscreenElement) {
    document.exitFullscreen().catch(() => {});
  }
}

document.addEventListener('pointerup', event => {
  // Not with a text box: the keyboard it brings up would go away again.
  if (wantFullscreen && !document.fullscreenElement && !event.target.closest?.('input, select, label')) {
    requestFullscreen();
  }
}, { capture: true });

// ---- the on-screen keyboard ----

// A text input of the page's own that the keyboard types into for the toolkit's text boxes: Avalonia's input only
// takes whole characters, and a phone's keyboard composes words, corrects them and deletes through the input's
// value instead. Its whole value goes back to the text box on every change.
let keyboardInput = null;
let keyboard = null;

function input() {
  if (keyboardInput) {
    return keyboardInput;
  }

  const element = document.createElement('input');
  element.className = 'ypool-keyboard';
  // Not a form to fill: no autofill bar over the keyboard, no address or card suggestions, no capitals forced.
  element.setAttribute('autocomplete', 'off');
  element.setAttribute('autocorrect', 'off');
  element.setAttribute('autocapitalize', 'off');
  element.setAttribute('spellcheck', 'false');
  element.setAttribute('enterkeyhint', 'send');
  element.setAttribute('aria-hidden', 'true');
  element.setAttribute('data-form-type', 'other');
  element.name = `ypool-${Math.random().toString(36).slice(2)}`;

  element.addEventListener('input', () => keyboard?.changed(element.value));
  element.addEventListener('keydown', event => {
    if (event.key === 'Enter') {
      event.preventDefault();
      keyboard?.enter();
    }
  });
  element.addEventListener('blur', () => {
    const closing = keyboard;
    keyboard = null;
    shiftPage(0);
    closing?.closed();
  });

  document.body.appendChild(element);
  keyboardInput = element;

  return element;
}

// The page is moved up while the keyboard covers the text box (the page keeps its size under the keyboard).
function shiftPage(by) {
  const page = document.getElementById('out');

  if (page) {
    page.style.transform = by > 0 ? `translateY(${-by}px)` : '';
  }
}

function keepInSight() {
  if (!keyboard || !window.visualViewport) {
    return;
  }

  const visibleBottom = visualViewport.offsetTop + visualViewport.height;
  const top = document.getElementById('out')?.getBoundingClientRect().top ?? 0;
  const pageTop = top + (keyboard.shift ?? 0);
  const boxBottom = pageTop + keyboard.bottom + 12;
  const shift = Math.max(0, Math.min(boxBottom - visibleBottom, pageTop + keyboard.top - 8));
  keyboard.shift = shift;
  shiftPage(shift);
}

window.visualViewport?.addEventListener('resize', keepInSight);

export function showKeyboard(text, password, top, bottom, changed, enter, closed) {
  const element = input();
  const previous = keyboard;
  keyboard = { changed, enter, closed, top, bottom, shift: previous?.shift ?? 0 };
  element.type = password ? 'password' : 'text';
  element.value = text;

  if (document.activeElement !== element) {
    element.focus({ preventScroll: true });
  }

  element.setSelectionRange(text.length, text.length);
  keepInSight();
}

export function setKeyboardText(text) {
  if (keyboardInput) {
    keyboardInput.value = text;
  }
}

export function hideKeyboard() {
  keyboard = null;
  shiftPage(0);
  keyboardInput?.blur();
}
