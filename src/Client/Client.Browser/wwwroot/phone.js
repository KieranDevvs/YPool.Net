// The phone's screens: sign-in, the room, what is round a table's game, and every question. The client says what there is to show
// (PhoneScreen.cs), and hears here what the player does. Nothing about the game is decided here.
import { canFullscreen, enterFullscreen, isFullscreen, leaveFullscreen, setSideways } from './ypool.js';

let root = null;
let act = () => {};
let words = {};
let pictures = {};
let state = null;
let cue = { pull: 0, x: 0, y: 0 };

// What is only the page's: which tab, which panel of its own is open, and how much of each chat has been seen.
const view = { tab: 'tables', panel: null, seen: new Map(), said: null, hint: '', hintAt: 0, showPassword: false, copied: false };

// ---- drawing: what is described is made or changed in place, so what is being typed or pressed stays ----

function h(tag, props, ...children) {
  return { tag, props: props ?? {}, key: props?.key, children: keyed(children, '') };
}

// Each child is known by its key, or by its place in the call: one that comes or goes doesn't make its neighbours change places.
function keyed(children, place) {
  return children.flatMap((child, at) => {
    if (child == null || child === false) {
      return [];
    }

    if (Array.isArray(child)) {
      return keyed(child, `${place}${at}.`);
    }

    return typeof child === 'object' ? { ...child, key: child.key ?? `${place}${at}` } : { text: String(child), key: `${place}${at}` };
  });
}

const ICONS = {
  menu: 'M3 6h18v2H3zM3 11h18v2H3zM3 16h18v2H3z',
  chat: 'M2 4h20v13H11l-5 5v-5H2zM4 6v9h4v2.500L10.500 15H20V6z',
  close: 'M5 7l2-2 5 5 5-5 2 2-5 5 5 5-2 2-5-5-5 5-2-2 5-5z',
};

const icon = name => h('i', { class: 'icon', icon: name, 'aria-hidden': 'true' });

function make(node) {
  const element = document.createElement(node.tag);
  element._props = {};
  element._kids = [];

  return element;
}

function dress(element, props) {
  const before = element._props;

  for (const name of new Set([...Object.keys(before), ...Object.keys(props)])) {
    const value = props[name];

    if (name === 'key' || name === 'ref') {
      continue;
    }

    if (name === 'value') {
      if (value !== undefined && element.value !== value) {
        element.value = value;
      }
    } else if (value === before[name]) {
      continue;
    } else if (name.startsWith('on')) {
      element[name.toLowerCase()] = value ?? null;
    } else if (name === 'icon') {
      element.innerHTML = `<svg viewBox="0 0 24 24"><path fill-rule="evenodd" d="${ICONS[value]}"/></svg>`;
    } else if (name === 'style') {
      element.style.cssText = value ?? '';
    } else if (value == null || value === false) {
      element.removeAttribute(name);
    } else {
      element.setAttribute(name, value === true ? '' : value);
    }
  }

  element._props = props;
}

function fill(parent, nodes) {
  const before = new Map(parent._kids.map(kid => [kid.key, kid]));
  const now = [];

  nodes.forEach(node => {
    if (node.text !== undefined) {
      const key = `text:${node.key}`;
      const kid = before.get(key) ?? { key, element: document.createTextNode('') };

      if (kid.element.data !== node.text) {
        kid.element.data = node.text;
      }

      now.push(kid);
      before.delete(key);

      return;
    }

    const key = `${node.tag}:${node.key}`;
    const kid = before.get(key) ?? { key, element: make(node) };
    before.delete(key);
    dress(kid.element, node.props);

    // An icon draws itself.
    if (!node.props.icon) {
      fill(kid.element, node.children);
    }

    now.push(kid);
  });

  for (const gone of before.values()) {
    gone.element.remove();
  }

  now.forEach((kid, at) => {
    if (parent.childNodes[at] !== kid.element) {
      parent.insertBefore(kid.element, parent.childNodes[at] ?? null);
    }
  });

  parent._kids = now;
  // Once everything is in its place.
  nodes.forEach((node, at) => node.props?.ref?.(now[at].element));
}

function draw() {
  if (!root || !state) {
    return;
  }

  const atEnd = [...root.querySelectorAll('.log')].filter(log => log.scrollHeight - log.scrollTop - log.clientHeight < 40);
  const screens = { login, room, table, left, window: () => null };
  root.className = state.screen.toLowerCase();
  fill(root, keyed([screens[state.screen.toLowerCase()](), state.sheets.map(sheet)], ''));

  for (const log of root.querySelectorAll('.log')) {
    if (atEnd.includes(log) || !log._shown) {
      log._shown = true;
      log.scrollTop = log.scrollHeight;
    }
  }

  drawCue();
}

const button = (className, content, onClick, props) => h('button', { type: 'button', class: className, onClick, ...props }, content);
const use = item => act('use', String(item.id), '');
const press = (className, item, props) => button(className, item.text, () => use(item), { disabled: !item.isEnabled, key: item.id, ...props });

// ---- sign-in ----

const FORMS = {
  SignIn: { send: 'enterRoom', boxes: [['password', 'current-password']] },
  Register: { send: 'createAccount', boxes: [['password', 'new-password'], ['confirmPassword', 'new-password']] },
  ChangePassword: { send: 'updatePassword', boxes: [['currentPassword', 'current-password'], ['newPassword', 'new-password'], ['confirmNewPassword', 'new-password']] },
  ResetPassword: { send: 'updatePassword', boxes: [['recoveryCode', 'off'], ['newPassword', 'new-password'], ['confirmNewPassword', 'new-password']] },
};

function login() {
  const form = state.login;

  if (form.mode === 'RecoveryCode') {
    return h('main', { class: 'page', key: 'code' }, box(words.loginTitle, 'section', { class: 'dialog code' },
      h('p', { class: 'message', role: 'status' }, form.message),
      h('span', null, words.recoveryCode),
      h('output', { class: 'secret' }, form.code.split(/(?<=-)/).map(part => h('span', null, part))),
      h('div', { class: 'buttons' },
        button('', view.copied ? `${words.copy} ✓` : words.copy, () => copy(form.code)),
        button('', words.continue, () => act('submit', '', JSON.stringify([form.code, '', '', '']))))));
  }

  const { send, boxes } = FORMS[form.mode];
  const field = (name, props) => h('label', { class: 'field', key: `${form.mode}-${name}` },
    h('span', null, words[name]), h('input', { name, autocapitalize: 'none', autocorrect: 'off', spellcheck: 'false', required: true, disabled: form.isBusy, ...props }));

  return h('main', { class: 'page', key: 'form' }, box(words.loginTitle, 'form', { class: 'dialog', key: `form-${form.clearings}`, novalidate: true, onSubmit: event => submit(event, boxes) },
    h('div', { class: 'modes' }, [['SignIn', 'signIn'], ['Register', 'register'], ['ChangePassword', 'changePassword'], ['ResetPassword', 'forgotPassword']].map(([mode, name]) =>
      h('label', { class: 'tick', key: mode }, h('input', { type: 'radio', name: 'mode', disabled: form.isBusy, onChange: () => act('form', '', mode),
        ref: element => { element.checked = form.mode === mode; } }), h('span', null, words[name])))),
    h('p', { class: 'message', role: 'status' }, form.message),
    h('label', { class: 'field', key: 'user' }, h('span', null, words.userName),
      h('input', { name: 'user', autocomplete: 'username', autocapitalize: 'none', autocorrect: 'off', spellcheck: 'false', enterkeyhint: 'next', disabled: form.isBusy,
        ref: element => { if (element._name !== form.name) { element.value = element._name = form.name; } } })),
    boxes.map(([name, fills]) => field(name, { type: view.showPassword || name === 'recoveryCode' ? 'text' : 'password', autocomplete: fills })),
    h('label', { class: 'tick', key: 'show' },
      h('input', { type: 'checkbox', onChange: event => { view.showPassword = event.target.checked; draw(); }, ref: element => { element.checked = view.showPassword; } }), h('span', null, words.showPassword)),
    h('div', { class: 'buttons', key: 'send' },
      h('button', { disabled: form.isBusy }, words[send]), button('', words.cancel, () => act('cancel', '', '')))));
}

// A window as the client draws its own: a grey one with a navy title.
const box = (title, tag, props, ...content) => h(tag, { 'aria-label': title, ...props }, h('header', { class: 'titlebar' }, h('h2', null, title)), h('div', { class: 'body' }, content));

function submit(event, boxes) {
  event.preventDefault();
  const typed = name => event.target.elements.namedItem(name)?.value ?? '';
  const fields = [typed('user').trim(), ...boxes.map(([name]) => typed(name))];
  document.activeElement?.blur();
  act('submit', '', JSON.stringify([...fields, '', '', ''].slice(0, 4)));
}

async function copy(text) {
  try {
    await navigator.clipboard.writeText(text);
  } catch {
    // Pages without HTTPS have no clipboard: the old way still works there.
    const box = document.createElement('textarea');
    box.value = text;
    box.style.cssText = 'position:fixed;opacity:0';
    document.body.append(box);
    box.select();
    const isDone = document.execCommand('copy');
    box.remove();

    if (!isDone) {
      return;
    }
  }

  view.copied = true;
  draw();
  setTimeout(() => { view.copied = false; draw(); }, 2000);
}

// ---- the room ----

const titlebar = (title, ...buttons) => h('header', { class: 'titlebar', key: 'title' }, h('img', { src: './favicon.svg', alt: '' }), h('h1', null, title), buttons);
const badge = count => count > 0 && h('b', { class: 'badge' }, String(count));

function room() {
  const now = state.room;
  const count = view.tab === 'chat' ? 0 : unread('room', now.chat);

  if (view.tab === 'chat') {
    view.seen.set('room', now.chat.count);
  }

  const tab = (name, text, fresh) => button(view.tab === name ? 'on' : '', [text, badge(fresh)], () => { view.tab = name; draw(); }, { key: name, role: 'tab', 'aria-selected': String(view.tab === name) });

  return h('div', { class: 'lobby', key: 'room' },
    titlebar(now.name, button('bare', icon('menu'), () => open('menu'), { 'aria-label': 'Menu' })),
    h('section', { class: `body ${view.tab}`, key: view.tab }, { tables, players, chat: () => chat(now.chat, now.isConnected) }[view.tab](now)),
    (now.status || now.reconnect) && h('div', { class: 'connection', key: 'connection', role: 'status' }, h('span', null, now.status), now.reconnect && press('', now.reconnect)),
    h('div', { class: 'actions', key: 'actions' }, press('', now.playNow), press('', now.createTable)),
    h('nav', { key: 'nav', role: 'tablist' }, tab('tables', `${words.tables} (${now.tables.length})`), tab('players', `${words.players} (${now.players.length})`), tab('chat', words.chat, count)),
    view.panel === 'menu' && panel(now.name, [now.menu.map(item => button('', item.text, () => { view.panel = null; use(item); }, { key: item.id, disabled: !item.isEnabled })), screenButtons()], 'khaki'));
}

const face = player => player?.picture && h('img', { class: 'face', src: player.picture, alt: '' });
const square = player => player?.color && h('i', { class: 'square', style: `background:${player.color}` });

function tables(now) {
  return [
    h('div', { class: 'strip', key: 'strip' }, h('span', null, words.table), h('span', null, words.whoIsWatching)),
    h('div', { class: 'rows', key: 'rows' },
      now.tables.length === 0 && h('p', { class: 'empty', key: 'empty' }, words.noTables),
      now.tables.map(card => h('article', { key: card.number },
        h('h2', null, `#${card.number}`),
        h('div', { class: 'seats' }, card.seats.map(player => h('span', { class: 'cell' }, face(player), square(player), h('span', null, player?.caption ?? ''))),
          h('span', { class: 'cell watching' }, h('span', null, card.watching))),
        h('p', { class: 'cell' }, card.options),
        h('div', { class: 'does' },
          card.isOurs ? button('flat', `${words.table} #${card.number}`, () => act('open', String(card.number), ''), { key: 'open' })
            : [card.join != null && button('flat', words.join, () => act('join', String(card.number), String(card.join)), { key: 'join' }),
              card.mayWatch && button('flat', words.watch, () => act('watch', String(card.number), ''), { key: 'watch' })])))),
  ];
}

const person = player => button('person',
  [square(player), face(player), h('span', null, player.caption), h('span', null, player.rating), h('span', { class: 'at' }, player.tables)],
  () => act('player', player.name, ''), { key: player.name, style: player.nameColor ? `color:${player.nameColor}` : undefined });

const players = now => [
  h('div', { class: 'strip person', key: 'strip' }, h('span', null, words.name), h('span', null, words.rating), h('span', { class: 'at' }, words.tablesColumn)),
  h('div', { class: 'rows', key: 'rows' }, now.players.map(person)),
];

const line = (said, key) => h('p', { style: said.color ? `color:${said.color}` : undefined, key }, said.picture && h('img', { class: 'face', src: said.picture, alt: '' }), said.text);

function chat(said, mayTalk) {
  return [
    h('form', { class: 'say', key: 'say', onSubmit: event => say(event, mayTalk) },
      h('label', null, h('span', null, words.say), h('input', { name: 'text', autocomplete: 'off', enterkeyhint: 'send' })), h('button', null, words.send)),
    h('div', { class: 'log', key: 'log', role: 'log' }, said.lines.map((one, at) => line(one, said.count - said.lines.length + at))),
  ];
}

function say(event, mayTalk) {
  event.preventDefault();
  const box = event.target.elements.namedItem('text');

  if (mayTalk && box.value) {
    act('say', '', box.value);
    box.value = '';
  }
}

function unread(name, said) {
  if (!view.seen.has(name)) {
    view.seen.set(name, said.count);
  }

  // Who came and went is no message.
  const fresh = said.count - view.seen.get(name);

  return fresh > 0 ? said.lines.slice(-fresh).filter(one => !one.text.startsWith('***')).length : 0;
}

// ---- panels ----

function open(name) {
  view.panel = name;
  draw();
}

const panel = (title, content, className) => h('div', { class: 'cover', key: 'panel', onClick: event => { if (event.target === event.currentTarget) { open(null); } } },
  h('section', { class: `dialog sheet ${className}`, role: 'dialog', 'aria-label': title },
    h('header', { class: 'titlebar' }, h('h2', null, title), button('bare', icon('close'), () => open(null), { 'aria-label': words.done })), h('div', { class: 'body' }, content)));

const screenButtons = () => canFullscreen() && button('', isFullscreen() ? words.leaveFullScreen : words.fullScreen, () => {
  if (isFullscreen()) {
    leaveFullscreen();
  } else {
    enterFullscreen();
  }

  open(null);
}, { key: 'screen' });

function sheet(window) {
  const parts = [];

  for (const item of window.items) {
    // Buttons that follow each other are one row.
    if (item.kind === 'Button') {
      if (!Array.isArray(parts.at(-1))) {
        parts.push([]);
      }

      parts.at(-1).push(press('', item));
    } else {
      parts.push(show(item));
    }
  }

  return h('div', { class: 'cover', key: `sheet${window.id}` }, h('section', { class: 'dialog sheet', role: 'dialog', 'aria-label': window.title },
    h('header', { class: 'titlebar' }, h('h2', null, window.title), window.mayClose && button('bare', icon('close'), () => act('close', String(window.id), ''), { 'aria-label': words.done })),
    h('div', { class: 'body' }, parts.map(part => Array.isArray(part) ? h('div', { class: 'buttons' }, part) : part))));
}

function show(item) {
  const choose = value => act('use', String(item.id), String(value));
  const key = item.id || undefined;

  switch (item.kind) {
    case 'Button':
      return press('', item);
    case 'Tab':
      return h('span', { class: 'tab' }, item.text);
    case 'TickBox':
    case 'Choice':
      return h('label', { class: 'tick', key }, h('input', { type: item.kind === 'Choice' ? 'radio' : 'checkbox', disabled: !item.isEnabled, ref: element => { element.checked = item.isOn; },
        onChange: () => choose('') }), h('span', null, item.text));
    case 'TextBox':
    case 'Password':
      return h('input', { key, class: 'typed', type: item.kind === 'Password' ? 'password' : 'text', autocomplete: 'off', value: item.text, disabled: !item.isEnabled,
        inputmode: /^\d+$/.test(item.text) ? 'numeric' : undefined, onInput: event => choose(event.target.value),
        onKeyDown: event => { if (event.key === 'Enter') { act('enter', String(item.id), ''); } } });
    case 'DropDown':
      return h('select', { key, disabled: !item.isEnabled, onChange: event => choose(event.target.selectedIndex), ref: element => { element.selectedIndex = item.chosen; } },
        item.choices.map(choice => h('option', null, choice)));
    case 'List':
      return h('div', { key, class: 'list', role: 'listbox' }, item.choices.map((choice, at) =>
        button(at === item.chosen ? 'on' : '', choice, () => choose(at), { role: 'option', 'aria-selected': String(at === item.chosen), disabled: !item.isEnabled })));
    case 'Chat':
      return h('div', { key, class: 'log', role: 'log' }, item.lines.map((said, at) => line(said, at)));
    case 'Pictures':
      return h('div', { key, class: 'pictures' }, item.choices.map((picture, at) => button(at === item.chosen ? 'on' : '', h('img', { src: picture, alt: String(at + 1) }), () => choose(at))));
    case 'Picture':
      return h('img', { class: 'picture', src: item.picture, alt: '' });
    case 'Text':
      return h('p', null, flowing(item.text));
    default:
      return h('hr');
  }
}

// ---- a table ----

// The original's texts break their lines for its narrow windows, in the middle of sentences too: those breaks go.
const flowing = text => text.replace(/\n(?=\p{Ll})/gu, ' ');

const upright = matchMedia('(orientation: portrait)');
upright.addEventListener('change', draw);

function table() {
  const now = state.table;
  const name = `table${now.number}`;
  const count = unread(name, now.chat);
  const hasButtons = now.start || now.seats.some(seat => seat.sit);

  // Upright, the chat is always there.
  if (upright.matches && view.panel === 'chat') {
    view.panel = null;
  }

  if (view.panel === 'chat' || upright.matches) {
    view.seen.set(name, now.chat.count);
  }

  if (now.status !== view.hint) {
    view.hint = now.status;
    view.hintAt = Date.now();
    setTimeout(draw, 6100);
  }

  const title = `${words.table} #${now.number} - ${now.title}`;
  const isFresh = Date.now() - view.hintAt < 6000;

  const late = now.seconds != null && now.seconds <= 10;
  const seconds = now.seconds ?? 0;

  return h('div', { class: `game${now.isRunning ? ' on' : ''}`, key: name },
    h('div', { class: 'stage', ref: watchStage }, h('div', { class: 'hole' })),
    h('div', { class: 'top' }, upright.matches && titlebar(title),
      button(upright.matches ? 'bare' : '', icon('menu'), () => open('menu'), { 'aria-label': 'Menu', key: `menu${upright.matches}` }),
      !upright.matches && button('', [icon('chat'), badge(count)], () => open('chat'), { 'aria-label': words.chat, key: 'chat' })),
    h('div', { class: 'who' }, now.seats.map((seat, at) => place(seat, at)),
      now.reset && button('khaki rack', now.reset.text, () => use(now.reset), { key: 'rack' }),
      now.isRunning && now.secondsPerShot > 0 && h('div', { class: late ? 'clock late' : 'clock', key: 'clock' }, h('b', null, `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`),
        h('i', { style: `width:${Math.min(100, 100 * seconds / now.secondsPerShot)}%` }))),
    h('div', { class: `over${now.isRunning ? ' running' : ''}` },
      !upright.matches && now.status && h('p', { class: now.isRunning && !isFresh ? 'bubble old' : 'bubble', key: 'hint', role: 'status' }, now.status),
      now.seats.map(seat => seat.sit).filter(Boolean).slice(0, 1).map(sit => press('large khaki', sit)), now.start && press('large teal', now.start)),
    upright.matches && h('p', { class: 'status', key: 'status', role: 'status' }, now.status),
    view.said && h('p', { class: 'bubble said', key: 'said', onClick: () => open('chat') }, view.said),
    h('div', { class: 'side' },
      h('div', { class: now.mayAim ? 'aim' : 'aim off' },
        turn('left'), h('button', { type: 'button', class: 'bare spin', 'aria-disabled': String(!now.mayAim), ref: dragMark, onClick: event => { if (state.table?.mayAim && !event.currentTarget._isDragged) { open('english'); } } }, english(), h('span', null, words.english)), turn('right')),
      h('div', { class: now.mayAim ? 'power' : 'power off', ref: element => hold(element, 'power', (event, start) => [0, (event.clientY - start.clientY) * 110 / (element.clientHeight * 0.82)]) },
        h('div', { class: 'tube' }, h('i', { class: 'level' })), h('div', { class: 'ticks' }), h('span', null, words.power))),
    upright.matches && h('div', { class: 'talk', key: 'talk' }, chat({ lines: now.chat.lines.slice(-30), count: now.chat.count }, true)),
    view.panel === 'menu' && panel(title, [
      button('', words.room, () => { view.panel = null; act('room', '', ''); }, { key: 'room' }),
      now.menu.map(item => item.kind === 'Button' ? item.isEnabled && button('', item.text, () => { view.panel = null; use(item); }, { key: item.id }) : show(item)),
      screenButtons(),
      now.others.length > 1 && h('div', { class: 'others', key: 'others' }, now.others.map(person)),
      h('div', { class: 'ways', key: 'ways' }, now.ways.map(item => button('', item.text, () => { view.panel = null; use(item); }, { key: item.id, disabled: !item.isEnabled })))], 'teal'),
    view.panel === 'chat' && panel(words.chat, chat(now.chat, true), 'talking'),
    view.panel === 'english' && panel(words.english, [
      h('div', { class: 'spinball', ref: element => hold(element, 'spin', event => {
        const ball = element.getBoundingClientRect();

        // The client's ball is 46 pixels wide, and the mark goes by half pixels.
        return [(event.clientX - ball.x - ball.width / 2) * 92 / ball.width, (event.clientY - ball.y - ball.height / 2) * 92 / ball.height];
      }) }, english()),
      h('div', { class: 'buttons' }, button('', words.reset, centre), button('', words.done, () => open(null)))], 'english'));
}

// The client's own ball, circle and marks, as large as it is asked for.
const english = () => h('span', { class: 'cueball' }, h('img', { src: pictures.english, alt: '' }), h('img', { class: 'center', src: pictures.englishaimcenter, alt: '' }), h('i', { class: 'reach' }),
  h('img', { class: 'mark', src: pictures.englishaim, alt: '' }));

const place = (seat, at) => h('div', { class: `place${seat.isAway ? ' away' : ''}`, key: at, onClick: () => { if (seat.player) { act('player', seat.player.name, ''); } } },
  h('span', { class: seat.hasTurn ? 'arrow' : 'arrow off' }), face(seat.player),
  h('b', { class: 'name' }, seat.player?.caption ?? ''),
  seat.playing && h('img', { class: 'ball', src: pictures[{ solids: 'typerb', stripes: 'typerbs' }[seat.playing] ?? `n${seat.playing}`], alt: seat.playing }),
  h('small', null, seat.hasTurn && seat.player?.isMe ? words.yourTurn : seat.isReady ? '✓' : seat.player?.rating ?? ''));

const turn = way => h('button', { type: 'button', class: 'khaki turnkey', 'aria-label': way, ref: element => holdKey(element, way) }, h('span', { class: `arrow ${way}` }));

// ---- fingers ----

// Fingers have numbers of their own here, apart from those on the table.
const FIRST = 1000000;

function send(what, id, kind, at) {
  act(what, String(FIRST + id), `${kind} ${Math.round(at[0])} ${Math.round(at[1])}`);
}

// On the small ball the mark comes along with the finger from where it is, wherever on the ball that touches. A tap leaves it alone.
function dragMark(element) {
  hold(element, 'spin', (event, start) => {
    const scale = 92 / element.querySelector('.cueball').clientWidth;

    return [start.mark.x + (event.clientX - start.clientX) * scale, start.mark.y + (event.clientY - start.clientY) * scale];
  }, 4);
}

// Moves come faster than the screen is drawn, and each works out the shot anew: one for each frame is enough.
// Until a finger has gone `slack` pixels it may be a tap, and nothing is held yet.
function hold(element, what, where, slack = 0) {
  element._where = where;

  if (element._held) {
    return;
  }

  const held = element._held = new Map();
  const flush = id => {
    const finger = held.get(id);

    if (finger?.moved && finger.isOn) {
      send(what, id, 'Drag', element._where(finger.moved, finger.start));
      finger.moved = null;
    }
  };

  const begin = event => {
    const finger = held.get(event.pointerId);
    finger.start = { clientX: event.clientX, clientY: event.clientY, mark: { x: cue.x, y: cue.y } };
    finger.isOn = true;
    element._isDragged = true;
    element.classList.add('held');
    send(what, event.pointerId, 'Press', element._where(event, finger.start));
  };

  element.addEventListener('pointerdown', event => {
    if (!state.table?.mayAim || held.size > 0) {
      return;
    }

    event.preventDefault();
    element.setPointerCapture(event.pointerId);
    element._isDragged = false;
    held.set(event.pointerId, { start: event, moved: null, isOn: false });

    if (slack === 0) {
      begin(event);
    }
  });
  element.addEventListener('pointermove', event => {
    const finger = held.get(event.pointerId);

    if (finger && !finger.isOn && state.table?.mayAim && Math.hypot(event.clientX - finger.start.clientX, event.clientY - finger.start.clientY) >= slack) {
      begin(event);
    } else if (finger?.isOn) {
      if (!finger.moved) {
        requestAnimationFrame(() => flush(event.pointerId));
      }

      finger.moved = event;
    }
  });

  const end = kind => event => {
    const finger = held.get(event.pointerId);

    if (finger) {
      if (kind === 'Release') {
        flush(event.pointerId);
      }

      held.delete(event.pointerId);
      element.classList.remove('held');

      if (finger.isOn) {
        send(what, event.pointerId, kind, [0, 0]);
      }
    }
  };

  element.addEventListener('pointerup', end('Release'));
  element.addEventListener('pointercancel', end('TakeAway'));
  element.addEventListener('lostpointercapture', end('TakeAway'));
}

function holdKey(element, way) {
  if (element._held !== undefined) {
    return;
  }

  element._held = false;
  const change = isDown => event => {
    if (element._held !== isDown) {
      element._held = isDown;
      event.preventDefault();

      if (isDown) {
        element.setPointerCapture(event.pointerId);
      }

      act('key', way, isDown ? 'down' : 'up');
    }
  };

  element.addEventListener('pointerdown', change(true));

  for (const over of ['pointerup', 'pointercancel', 'lostpointercapture']) {
    element.addEventListener(over, change(false));
  }

  element.addEventListener('contextmenu', event => event.preventDefault());
}

// To the middle of the ball: as if a finger had put it there.
function centre() {
  for (const kind of ['Press', 'Release']) {
    send('spin', 0, kind, [0, 0]);
  }
}

function drawCue() {
  root.style.setProperty('--pull', cue.pull / 120);
  root.style.setProperty('--mark-x', cue.x / 92);
  root.style.setProperty('--mark-y', cue.y / 92);
}

// ---- the table's part of the page ----

let stage = null;
let told = '';
const stageWatch = new ResizeObserver(tellStage);

function watchStage(element) {
  if (stage !== element) {
    stageWatch.disconnect();
    stageWatch.observe(stage = element);
  }

  tellStage();
}

function tellStage() {
  if (!stage?.isConnected) {
    return;
  }

  const page = document.getElementById('out').getBoundingClientRect();
  const box = stage.getBoundingClientRect();
  const place = [box.x - page.x, box.y - page.y, box.width, box.height].map(side => side.toFixed(1)).join(' ');

  // Not from within the client's own call.
  if (place !== told) {
    told = place;
    setTimeout(() => act('stage', '', place));
  }
}

addEventListener('resize', tellStage);

// ---- a phone's own ----

let lock = null;
let isAwake = false;

async function keepAwake(on) {
  isAwake = on;

  if (!on) {
    lock?.release().catch(() => {});
    lock = null;
  } else if (!lock && document.visibilityState === 'visible') {
    try {
      lock = await navigator.wakeLock?.request('screen');
      lock?.addEventListener('release', () => { lock = null; });
    } catch {
      // The phone says no (its battery is low), or can't.
    }
  }
}

document.addEventListener('visibilitychange', () => keepAwake(state?.table?.isPlaying === true));

// The on-screen keyboard covers the bottom of the page: what is typed in goes above it.
function followKeyboard() {
  const covered = Math.max(0, innerHeight - visualViewport.height - visualViewport.offsetTop);
  root?.style.setProperty('--keyboard', `${covered}px`);
  root?.classList.toggle('typing', covered > 100);

  if (covered > 100) {
    document.activeElement?.scrollIntoView?.({ block: 'nearest' });
  }
}

window.visualViewport?.addEventListener('resize', followKeyboard);

// ---- the client's side ----

export function loadFont(weight, file) {
  // The bytes are the client's own memory: they are copied before anything else happens there.
  const font = new FontFace('YPool', file.slice().buffer, { weight });
  document.fonts.add(font);
  font.load().catch(() => {});
}

export function startPhone(text, images, action) {
  words = JSON.parse(text);
  pictures = JSON.parse(images);
  act = action;
  root = document.createElement('div');
  root.id = 'phone';
  root._kids = [];
  const language = words.language.replace('us', 'en').replace('_', '-');
  root.lang = language;
  root.dir = ['ar', 'fa', 'he', 'ur'].includes(language) ? 'rtl' : 'ltr';
  document.body.append(root);
}

export function showPhone(text) {
  const before = state;
  state = JSON.parse(text);

  if (before?.screen !== state.screen || before?.table?.number !== state.table?.number) {
    view.panel = null;
    view.said = null;
    setSideways(state.screen === 'Table');
  }

  const was = before?.table;
  const now = state.table;

  if (now && was?.number === now.number) {
    if (now.isMyTurn && !was.isMyTurn) {
      navigator.vibrate?.(80);
    }

    if (!now.mayAim && view.panel === 'english') {
      view.panel = null;
    }

    if (now.chat.count > was.chat.count && view.panel !== 'chat') {
      const line = view.said = now.chat.lines.at(-1).text;
      setTimeout(() => { if (view.said === line) { view.said = null; draw(); } }, 5000);
    }
  }

  if (isAwake !== (now?.isPlaying === true)) {
    keepAwake(!isAwake);
  }

  draw();
}

export function showCue(pull, x, y) {
  cue = { pull, x, y };
  drawCue();
}

function left() {
  return h('main', { class: 'page', key: 'left' }, box('YPool.Net', 'section', { class: 'dialog' }, h('p', null, words.disconnected), h('div', { class: 'buttons' }, button('', words.enterRoom, () => location.reload()))));
}
