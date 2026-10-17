/* p-class.js — live classroom: pre-join, waiting room, live (student/teacher), tools, breakouts, summary, removed */

const PPL = [
  { n: 'مریم صالحی', t: 1, tc: '#335B78', spk: 1, talk: 38 },
  { n: 'نیما احمدی', tc: '#3D5A4E', talk: 9, self: 1 },
  { n: 'سارا کریمی', tc: '#4A4466', hand: 1, talk: 12 },
  { n: 'مهسا رضایی', cam: false, talk: 11, muted: 1 },
  { n: 'آرش محمدی', tc: '#5A4A3E', talk: 8, muted: 1 },
  { n: 'الهام شریفی', tc: '#2F4F63', talk: 10 },
  { n: 'کیان صادقی', tc: '#4D5B3A', talk: 2, muted: 1, low: 1 },
  { n: 'ترانه موسوی', tc: '#553F52', talk: 7, muted: 1 },
  { n: 'پارسا نوری', cam: false, talk: 3, muted: 1, low: 1 }
];
const AGENDA = [['گرم‌کردن', 10], ['واژگان سفر', 20], ['تمرین شنیداری', 25], ['گروه‌های کوچک', 20], ['جمع‌بندی', 15]];

function rtile(p, o = {}) {
  const self = p.self && o.role === 'student';
  const muted = self ? ui('mic', '0') !== '1' : p.muted;
  const camOff = self ? ui('cam', '1') !== '1' : p.cam === false;
  const hand = self ? ui('hand', '0') === '1' : (p.hand && o.role !== 'none');
  const tt = o.role === 'teacher' && !p.t ? `<span class="tt${p.low ? ' lo' : ''}" title="سهم صحبت"><i style="--v:${Math.min(100, p.talk * 5)}%"></i></span>` : '';
  return `<div class="tile${camOff ? '' : ' cam'}${p.spk ? ' spk' : ''}" style="--tc:${p.tc || '#29465F'};--av:${avc(p.n)}${o.style ? ';' + o.style : ''}">${camOff ? `<span class="face">${p.n[0]}</span>` : ''}${hand ? `<span class="tbadge hand">${ic('hand', 's')}${o.small ? '' : 'دست'}</span>` : muted ? `<span class="tbadge">${ic('micOff', 's')}</span>` : ''}<span class="tag">${p.spk ? ic('vol', 's') : ''}${p.n}${self ? ' (شما)' : p.t ? ' · استاد' : ''}${tt}</span>${o.menu ? `<span class="tmenu"><button type="button" aria-label="بستن میکروفون ${p.n}">${ic('micOff', 's')}</button><button type="button" aria-label="بستن دوربین ${p.n}">${ic('videoOff', 's')}</button><button type="button" aria-label="گزینه‌های بیشتر">${ic('moreV', 's')}</button></span>` : ''}</div>`;
}

function rtop(o, ctx) {
  const m = ctx.dev === 'mobile';
  const title = `<div class="rtitle"><b class="lat ltr" style="text-align:right">General English · B1</b><span>${m ? 'جلسهٔ ۷' : 'انگلیسی عمومی ۳ · جلسهٔ ۷ از ۲۴'}</span></div>`;
  if (m) return `<header class="rtop" data-wf="Top bar (phone) · class, timer, audio">${title}<span class="rchip"><span class="lv"></span><span class="num">۴۲:۱۳</span></span><span class="ms-auto"></span><button type="button" class="cb" aria-label="خروجی صدا: بلندگو"><span class="k" style="width:40px;height:40px">${ic('vol', 's')}</span></button><button type="button" class="cb" aria-label="چرخش دوربین"><span class="k" style="width:40px;height:40px">${ic('camSwap', 's')}</span></button></header>`;
  const step = o.breakout ? 3 : 2;
  return `<header class="rtop" data-wf="Top bar · class, live timer, lesson agenda, network, people">${title}
    <span class="rchip"><span class="lv"></span><span class="num">۴۲:۱۳</span></span>
    <div class="agenda" title="برنامهٔ جلسه"><span class="segs">${AGENDA.map((a, i) => `<i class="${i < step ? 'd' : i === step ? 'c' : ''}" title="${a[0]}"></i>`).join('')}</span><span><b>${AGENDA[step][0]}</b> · ${o.breakout ? '۴ دقیقه مانده' : '۸ دقیقه مانده'}</span></div>
    <span class="ms-auto"></span>
    <span class="rchip">${ic('signal')}اتصال عالی</span>
    ${o.role === 'teacher' ? `<span class="rchip" style="background:var(--warn-1);color:var(--warn)">${ic('door')}۲ در انتظار</span>` : ''}
    <span class="rchip">${ic('users')}<span class="num">۹ از ۱۰</span></span>
  </header>`;
}

function panelBody(kind, o) {
  if (kind === 'chat') return `<div class="rp-b" data-scroll="chat">
    <p class="xs faint" style="text-align:center">مریم صالحی جلسه را شروع کرد · ۱۸:۰۰</p>
    <div class="msg t">${av('مریم صالحی', 's')}<div class="mb"><div class="mn">مریم صالحی ${pill('استاد', 'teal')}<time>۱۸:۲۴</time></div><div class="mtext lat ltr">Today: travel plans. Open the workbook, page 42.</div></div></div>
    <div class="wordc"><div class="row between"><span class="xs tl m6">${ic('bookmark', 's')} واژهٔ سنجاق‌شده</span><span class="xs faint">۱۸:۲۶</span></div><span class="w">itinerary</span><span class="ipa">/aɪˈtɪn.ər.ər.i/ · noun</span><span class="sm">برنامهٔ سفر؛ فهرست جاها و زمان‌ها</span><span class="ex">What’s on your itinerary for Friday?</span><button type="button" class="btn ${ui('saved') === '1' ? 'soft' : 'sec'} sm" ${setA('saved=1')}>${ic(ui('saved') === '1' ? 'check' : 'plus', 's')}${ui('saved') === '1' ? 'در واژه‌های من ذخیره شد' : 'ذخیره در واژه‌های من'}</button></div>
    <div class="msg">${av('سارا کریمی', 's')}<div class="mb"><div class="mn">سارا کریمی<time>۱۸:۲۷</time></div><div class="lat ltr">Can we say “schedule” instead?</div></div></div>
    <div class="msg t">${av('مریم صالحی', 's')}<div class="mb"><div class="mn">مریم صالحی<time>۱۸:۲۸</time></div><div class="mtext"><span class="lat ltr">Close!</span> اما itinerary یعنی کل برنامهٔ سفر، نه فقط ساعت‌ها.</div></div></div>
    <div class="msg">${av('آرش محمدی', 's')}<div class="mb"><div class="mn">آرش محمدی<time>۱۸:۳۰</time></div><div>می‌شود تلفظش را یک بار دیگر بگویید؟</div></div></div>
    <div class="row gap-s xs mut" style="justify-content:center">${pill(ic('repeat', 's') + '۳ نفر: دوباره بگو', 'out')}${pill(ic('check', 's') + '۵ نفر: فهمیدم', 'out')}</div>
  </div><div class="rp-f"><label class="grow"><span class="sr">پیام</span><input class="inp" style="height:42px" placeholder="پیام به همه…"></label>${o.role === 'teacher' ? `<button type="button" class="btn sec sm ic" aria-label="سنجاق واژه">${ic('bookmark', 's')}</button>` : ''}<button type="button" class="btn pri sm ic" aria-label="ارسال">${ic('send', 's flip')}</button></div>`;
  if (kind === 'people') {
    const T = o.role === 'teacher';
    const sorted = PPL.filter(p => !p.t).slice().sort((a, b) => b.talk - a.talk);
    return `<div class="rp-b" data-scroll="ppl">
      ${T ? `<div class="row gap-s wrap-r"><button type="button" class="btn sec sm">${ic('micOff', 's')}بی‌صدا کردن همه</button><button type="button" class="btn sec sm" ${setA('lock=!0')}>${ic(ui('lock', '0') === '1' ? 'lock' : 'unlock', 's')}${ui('lock', '0') === '1' ? 'ورود قفل است' : 'قفل ورود'}</button></div>
      <div class="card s col gap-s" style="background:var(--warn-1);border-color:transparent"><div class="row between"><b class="sm" style="color:var(--warn)">اتاق انتظار (۲)</b><button type="button" class="lnk xs">پذیرش همه</button></div>${['رها جعفری', 'امیر حسینی'].map(n => `<div class="row gap-s">${av(n, 's')}<span class="sm m6 grow">${n}</span><button type="button" class="btn pri xs">پذیرش</button><button type="button" class="btn ghost xs">رد</button></div>`).join('')}</div>
      <div class="col gap-s"><div class="row between"><b class="sm">سهم صحبت در این جلسه</b><span class="xs faint">استاد ۳۸٪</span></div>${sorted.map(p => `<div class="row gap-s xs"><span style="width:84px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis" class="m6">${p.n.split(' ')[0]}</span><div class="grow">${bar(p.talk * 5, p.low ? 'warn' : '')}</div><span class="num mut" style="width:30px">${pct(p.talk)}</span>${p.low ? `<button type="button" class="btn soft xs">دعوت</button>` : '<span style="width:46px"></span>'}</div>`).join('')}<p class="xs mut">${ic('info', 's')} کیان و پارسا کمتر از ۵٪ صحبت کرده‌اند.</p></div>
      <div class="hr"></div>` : ''}
      <b class="sm">در کلاس (۹)</b>
      ${PPL.slice().sort((a, b) => (b.hand || 0) - (a.hand || 0)).map(p => `<div class="person">${av(p.n, 's')}<span class="col grow" style="gap:0;min-width:0"><span class="pn">${p.n}${p.self ? ' (شما)' : ''}</span><span class="xs mut">${p.t ? 'استاد' : p.hand ? 'دستش بالاست' : p.muted ? 'میکروفون بسته' : 'در حال گوش دادن'}</span></span>${p.hand && T ? `<button type="button" class="btn soft xs ic" aria-label="اجازهٔ صحبت به ${p.n}" title="اجازهٔ صحبت">${ic('hand', 's')}</button>` : ''}${T && !p.t ? `<span class="pa"><button type="button" class="${p.muted ? 'off' : ''}" aria-label="${p.muted ? 'اجازهٔ میکروفون' : 'بستن میکروفون'}">${ic(p.muted ? 'micOff' : 'mic')}</button><button type="button" aria-label="دوربین">${ic(p.cam === false ? 'videoOff' : 'video')}</button><button type="button" aria-label="بیشتر: اخراج از کلاس">${ic('moreV')}</button></span>` : `<span class="pa" style="color:var(--faint)">${ic(p.muted ? 'micOff' : 'mic', 's')}</span>`}</div>`).join('')}
    </div>${T ? '' : `<div class="rp-f"><button type="button" class="btn sec block">${ic('mic', 's')}درخواست اجازهٔ میکروفون</button></div>`}`;
  }
  if (kind === 'words') return `<div class="rp-b" data-scroll="words"><p class="xs mut">واژه‌هایی که استاد در این جلسه سنجاق کرده؛ همه در «واژه‌های من» ذخیره می‌شوند.</p>${[['itinerary', '/aɪˈtɪn.ər.ər.i/', 'برنامهٔ سفر', 'What’s on your itinerary?'], ['layover', '/ˈleɪ.oʊ.vər/', 'توقف بین دو پرواز', 'We had a six-hour layover in Doha.'], ['boarding pass', '/ˈbɔːr.dɪŋ ˌpæs/', 'کارت پرواز', 'Have your boarding pass ready.'], ['check in', '/tʃek ɪn/', 'پذیرش (هتل یا پرواز)', 'You can check in online.'], ['jet lag', '/ˈdʒet ˌlæɡ/', 'خستگی ناشی از اختلاف ساعت', 'I always get jet lag flying east.']].map(([w, ipa, m, ex], i) => `<div class="wordc"><div class="row between"><span class="w">${w}</span><button type="button" class="btn ghost xs ic" aria-label="تلفظ">${ic('vol', 's')}</button></div><span class="ipa">${ipa}</span><span class="sm">${m}</span>${i < 2 ? `<span class="ex">${ex}</span>` : ''}</div>`).join('')}</div><div class="rp-f"><span class="xs mut grow">۵ واژه · مرور در پنل بعد از کلاس</span>${o.role === 'teacher' ? `<button type="button" class="btn pri sm">${ic('plus', 's')}واژهٔ تازه</button>` : ''}</div>`;
  return `<div class="rp-b" data-scroll="files">${[['audio', 'Unit 7 · At the airport.mp3', 'شنیداری · ۴:۱۲'], ['file', 'Workbook · page 42.pdf', 'PDF · ۱٫۱ مگابایت'], ['note', 'Boarding-pass worksheet.pdf', 'کاربرگ']].map(([i, n, m]) => `<div class="card s row gap-m"><span class="ico">${ic(i)}</span><span class="col grow" style="gap:0;min-width:0"><b class="sm lat ltr" style="text-align:right">${n}</b><span class="xs mut">${m}</span></span>${o.role === 'teacher' && i === 'audio' ? `<a class="btn pri xs" ${go('class-tools')}>پخش برای همه</a>` : `<button type="button" class="btn ghost xs ic" aria-label="باز کردن">${ic('ext', 's')}</button>`}</div>`).join('')}</div>${o.role === 'teacher' ? `<div class="rp-f"><button type="button" class="btn sec block">${ic('upload', 's')}افزودن از کتابخانه یا آپلود</button></div>` : ''}`;
}
function rpanel(kind, o) {
  const t = [['chat', 'گفتگو', 3], ['people', 'افراد', 9], ['words', 'واژه‌ها', 5], ['files', 'فایل‌ها']];
  return `<div class="rp-h"><div class="grow">${tabs(t.map(([v, x, c]) => [v, x, c]), kind, 'panel')}</div><button type="button" class="btn ghost sm ic" ${setA('panel=none')} aria-label="بستن پنل">${ic('x', 's')}</button></div>${panelBody(kind, o)}`;
}

function rbar(o, ctx) {
  const m = ctx.dev === 'mobile';
  const mic = ui('mic', o.role === 'teacher' ? '1' : '0') === '1', cam = ui('cam', '1') === '1', hand = ui('hand', '0') === '1', rx = ui('react') === '1';
  const pnl = ui('panel', o.panel);
  const cb = (k, icn, label, cls = '', attrs = '', badge = '') => {
    const a = attrs.startsWith('href');
    return `<${a ? 'a' : 'button type="button"'} class="cb ${cls}" ${attrs} aria-label="${label}"${a ? '' : ` aria-pressed="${/act|off|hand/.test(cls)}"`}><span class="k">${ic(icn)}</span><span class="lb">${label}</span>${badge ? `<span class="bd">${badge}</span>` : ''}</${a ? 'a' : 'button'}>`;
  };
  const reactPop = rx ? `<div class="pop" role="menu">${[['check', 'فهمیدم'], ['repeat', 'دوباره بگو'], ['slow', 'آهسته‌تر'], ['quiz', 'سؤال دارم'], ['clap', 'آفرین']].map(([i, t]) => `<button type="button" role="menuitem" ${setA('react=')}>${ic(i, 's')}${t}</button>`).join('')}</div>` : '';
  if (m) return `<footer class="rbar" data-wf="Control bar (phone) · 6 essentials, rest in More">
    <div class="mid">${cb('mic', mic ? 'mic' : 'micOff', mic ? 'میکروفون' : 'میکروفون بسته', mic ? '' : 'off', setA('mic=' + (mic ? '0' : '1')))}${cb('cam', cam ? 'video' : 'videoOff', 'دوربین', cam ? '' : 'off', setA('cam=' + (cam ? '0' : '1')))}${o.role === 'student' ? cb('hand', 'hand', 'دست', hand ? 'hand' : '', setA('hand=' + (hand ? '0' : '1'))) : cb('br', 'split', 'گروه‌ها', '', go('breakout'))}${cb('chat', 'chat', 'گفتگو', pnl === 'chat' ? 'act' : '', setA('panel=' + (pnl === 'chat' ? 'none' : 'chat')), '۳')}${cb('more', 'more', 'بیشتر', '', setA('rmore=1'))}<a class="cb" ${go('class-summary')} aria-label="ترک کلاس"><span class="k" style="background:var(--live);color:#fff">${ic('phone')}</span><span class="lb">خروج</span></a></div></footer>`;
  return `<footer class="rbar" data-wf="Control bar · Meet-style centre group, labelled; panels on the end side">
    <div class="rtitle d-only" style="min-width:150px"><b class="num">۱۸:۴۲</b><span>B1-پاییز-۰۲</span></div>
    <div class="mid">
      ${cb('mic', mic ? 'mic' : 'micOff', mic ? 'میکروفون' : 'میکروفون بسته', mic ? '' : 'off', setA('mic=' + (mic ? '0' : '1')))}
      ${cb('cam', cam ? 'video' : 'videoOff', 'دوربین', cam ? '' : 'off', setA('cam=' + (cam ? '0' : '1')))}
      ${cb('vol', 'vol', 'بلندگو')}
      ${o.role === 'student' ? cb('hand', 'hand', hand ? 'پایین آوردن دست' : 'بالا بردن دست', hand ? 'hand' : '', setA('hand=' + (hand ? '0' : '1'))) : ''}
      <span style="position:relative">${cb('react', 'smile', 'واکنش', rx ? 'act' : '', setA('react=' + (rx ? '' : '1')))}${reactPop}</span>
      ${cb('cc', 'cc', 'زیرنویس', ui('cc', o.cc || '0') === '1' ? 'act' : '', setA('cc=' + (ui('cc', o.cc || '0') === '1' ? '0' : '1')))}
      ${cb('board', 'board', 'وایت‌برد', o.view === 'board' ? 'act' : '', go('class-tools'))}
      ${o.role === 'teacher' ? cb('br', 'split', 'گروه‌ها', o.breakout ? 'act' : '', go('breakout')) : ''}
      ${cb('more', 'more', 'بیشتر')}
      <a class="leave" ${go('class-summary')}>${ic('phone')}<span class="dt-only">ترک کلاس</span></a>
    </div>
    <div class="row gap-xs">${cb('people', 'users', 'افراد', pnl === 'people' ? 'act' : '', setA('panel=' + (pnl === 'people' ? 'none' : 'people')), o.role === 'teacher' ? '۲' : '')}${cb('chat', 'chat', 'گفتگو', pnl === 'chat' ? 'act' : '', setA('panel=' + (pnl === 'chat' ? 'none' : 'chat')), pnl === 'chat' ? '' : '۳')}${cb('words', 'words', 'واژه‌ها', pnl === 'words' ? 'act' : '', setA('panel=' + (pnl === 'words' ? 'none' : 'words')))}</div>
  </footer>`;
}

function room(ctx, o) {
  const m = ctx.dev === 'mobile';
  const pnl = ui('panel', m ? 'none' : o.panel);
  const cc = ui('cc', o.cc || '0') === '1';
  const caps = cc ? `<div class="caps" data-wf="Live captions (optional, new)"><span class="xs" style="opacity:.7">مریم صالحی:</span> <span class="ltr">So, what’s on your itinerary for the weekend?</span></div>` : '';
  const stage = o.stage(ctx, o);
  const panelEl = !m && pnl !== 'none' ? `<aside class="rpanel" data-wf="Side panel · chat, people, words, files">${rpanel(pnl, o)}</aside>` : '';
  const sheet = m && pnl !== 'none' ? `<div class="ov"><div class="scrim" ${setA('panel=none')}></div><div class="sheet" style="padding:0;display:flex;flex-direction:column;height:78%"><div style="padding-top:10px"></div><div class="rpanel" style="display:flex;position:static;box-shadow:none;width:100%;flex:1;border-radius:0;min-height:0">${rpanel(pnl, o)}</div></div></div>` : '';
  const more = m && ui('rmore') === '1' ? `<div class="ov"><div class="scrim" ${setA('rmore=')}></div><div class="sheet"><div class="g" style="--cm:3;gap:8px">${[['users', 'افراد', 'panel=people;rmore='], ['words', 'واژه‌ها', 'panel=words;rmore='], ['folder', 'فایل‌ها', 'panel=files;rmore='], ['smile', 'واکنش', 'rmore='], ['cc', 'زیرنویس', 'cc=1;rmore='], ['board', 'وایت‌برد', ''], ['spk', 'چیدمان', 'rmore='], ['signal', 'کیفیت اتصال', 'rmore='], ['vol', 'خروجی صدا', 'rmore=']].map(([i, t, s]) => s || i !== 'board' ? `<button type="button" class="col gap-xs" style="align-items:center;padding:14px 6px;border-radius:14px;background:var(--paper);font-size:12.5px;font-weight:600" ${setA(s || 'rmore=')}>${ic(i)}${t}</button>` : `<a class="col gap-xs" style="align-items:center;padding:14px 6px;border-radius:14px;background:var(--paper);font-size:12.5px;font-weight:600" ${go('class-tools')}>${ic(i)}${t}</a>`).join('')}</div><p class="xs mut" style="margin-top:12px">واکنش‌های کلاس: ${['فهمیدم', 'دوباره بگو', 'آهسته‌تر', 'سؤال دارم'].map(x => `<span class="pill out" style="margin:2px">${x}</span>`).join('')}</p></div></div>` : '';
  return `<div class="app room" data-wf="${o.wf || ''}">${rtop(o, ctx)}<div class="rmain"><div class="stage">${stage}${caps}</div>${panelEl}</div>${rbar(o, ctx)}${sheet}${more}${o.over ? o.over(ctx) : ''}</div>`;
}

const galleryStage = role => (ctx) => {
  if (ctx.dev === 'mobile') {
    const main = PPL[0];
    return `<div class="tile cam spk" style="flex:1;--tc:${main.tc}" data-wf="Speaker view (phone) · active speaker + self view">${''}<span class="tag">${ic('vol', 's')}${main.n} · استاد</span>${role === 'student' ? `<div class="pip">${rtile(PPL[1], { role, small: 1, style: 'position:absolute;inset:0;border-radius:12px' })}</div>` : ''}</div>
    <div class="strip" data-wf="Filmstrip · swipe">${PPL.slice(role === 'student' ? 2 : 1).map(p => rtile(p, { role, small: 1 })).join('')}</div>`;
  }
  const layout = ui('lay', 'grid');
  if (layout === 'spk') return `<div class="tile cam spk" style="flex:1;--tc:${PPL[0].tc}"><span class="tag">${ic('vol', 's')}${PPL[0].n} · استاد</span></div><div class="strip">${PPL.slice(1).map(p => rtile(p, { role, small: 1 })).join('')}</div>`;
  return `<div class="gal" style="--gc:3" data-wf="Gallery · 3×3 for 9 people, speaker ring in teal">${PPL.map((p, i) => rtile(p, { role, menu: role === 'teacher' && i === 6 })).join('')}</div>`;
};
const layoutSwitch = () => `<div class="row gap-xs dt-only" style="position:absolute;top:-2px;inset-inline-end:0;z-index:3"></div>`;

/* ---------- pre-join ---------- */
page('prejoin', {
  g: 'Live classroom', en: 'Pre-join check', fa: 'آماده‌سازی پیش از ورود', path: '/classroom/[sessionId]', role: 'student',
  n: { goal: 'Make sure mic, camera, speaker and network work, and remind the student what today’s lesson is.', pts: ['Large self-preview with mic/camera toggles on the video, a live mic meter and a speaker test.', 'Network check rows explain TURN fallback in plain words.', 'Class card shows teacher, who is already inside, today’s agenda and homework due, which Meet and Skyroom do not.', 'Phones: preview first, one sticky “Join class” button, class details below.'], add: ['Agenda and “already inside” avatars on the pre-join card.'] }
}, ctx => {
  const mic = ui('mic', '1') === '1', cam = ui('cam', '1') === '1';
  const join = `<a class="btn pri lg block" ${go('class-live-student')}>${ic('video')}ورود به کلاس</a>`;
  return `<div class="app pub"><div class="pscroll" data-scroll="pj">
  <header class="ptop"><div class="wrap">${logo()}<span class="ms-auto"></span><a class="btn ghost sm" ${go('dash-student')}>${ic('arrowR', 's')}بازگشت به داشبورد</a></div></header>
  <main class="sect s"><div class="wrap split t-stack" style="--aside:420px">
    <div class="col gap-m">
      <div class="preview" data-wf="Self preview · toggles on video, mic meter">${rtile({ n: 'نیما احمدی', tc: '#3D5A4E', cam: cam ? undefined : false }, { role: 'none' })}
        <div style="position:absolute;top:14px;inset-inline-start:14px;z-index:2" class="rchip">${mic ? `<span class="meter" aria-label="سطح صدای میکروفون">${[40, 70, 100, 60, 30].map((h, i) => `<i style="height:${h}%"${i > 3 ? ' class="o"' : ''}></i>`).join('')}</span>صدای شما شنیده می‌شود` : `${ic('micOff', 's')}میکروفون بسته است`}</div>
        <div class="pv-bar"><button type="button" class="cb ${mic ? '' : 'off'}" ${setA('mic=' + (mic ? '0' : '1'))} aria-label="میکروفون" aria-pressed="${!mic}"><span class="k">${ic(mic ? 'mic' : 'micOff')}</span></button><button type="button" class="cb ${cam ? '' : 'off'}" ${setA('cam=' + (cam ? '0' : '1'))} aria-label="دوربین" aria-pressed="${!cam}"><span class="k">${ic(cam ? 'video' : 'videoOff')}</span></button></div>
      </div>
      <div class="g" style="--c:3;--ct:3;--cm:1;gap:12px" data-wf="Device pickers">${fld('میکروفون', sel(['میکروفون داخلی', 'هدست بلوتوث']))}${fld('دوربین', sel(['دوربین داخلی', 'دوربین USB']))}<label class="fld"><span class="lbl">بلندگو</span><span class="row gap-s">${sel(['بلندگوی سیستم', 'هدست بلوتوث'])}<button type="button" class="btn sec ic" aria-label="پخش صدای آزمایشی">${ic('play', 's')}</button></span></label></div>
      <div class="card s col gap-s" data-wf="Connection check">${[['ok', 'اتصال به سرور کلاس', 'برقرار'], ['ok', 'میکروفون و دوربین', 'اجازه داده شد'], ['warn', 'شبکهٔ شما محدود است', 'از سرور میانی (TURN) وصل می‌شویم؛ کمی تأخیر ممکن است.']].map(([k, t, s]) => `<div class="row gap-m"><span class="ico ${k}" style="width:30px;height:30px;border-radius:9px">${ic(k === 'ok' ? 'check' : 'info', 's')}</span><span class="col grow" style="gap:0"><b class="sm">${t}</b><span class="xs mut">${s}</span></span></div>`).join('')}</div>
    </div>
    <aside class="col gap-m">
      <div class="card col gap-m" data-wf="Today’s class · teacher, who’s inside, agenda, homework">
        <div class="row gap-s">${lvl('B1', 'l')}<div class="col grow" style="gap:0"><b class="h3">انگلیسی عمومی ۳ · جلسهٔ ۷</b><span class="sm mut">امروز ۱۸:۰۰ تا ۱۹:۳۰ · مریم صالحی</span></div></div>
        <div class="row gap-s well">${avs(['مریم صالحی', ...D.st.slice(1, 5)])}<span class="sm"><b>۶ نفر</b> داخل کلاس‌اند</span>${pill('زنده', 'live', true)}</div>
        <div class="col gap-s"><b class="sm">برنامهٔ امروز</b>${AGENDA.map(([t, mi]) => `<div class="row between sm"><span class="row gap-s">${ic('clock', 's')}${t}</span><span class="mut num">${fa(mi)} دقیقه</span></div>`).join('')}</div>
        <div class="note warn">${ic('inbox')}<div class="col" style="gap:0"><b class="sm">تکلیف: Writing · My last holiday</b><span class="xs">مهلت امروز ۲۳:۵۹ · هنوز تحویل نشده</span></div></div>
        <label class="check sm"><input type="checkbox">با میکروفون خاموش وارد شو</label>
        <div class="dt-only">${join}</div>
      </div>
    </aside>
  </div></main></div><div class="mcta m-only">${join}</div></div>`;
});

/* ---------- waiting room ---------- */
page('waiting', {
  g: 'Live classroom', en: 'Waiting room', fa: 'اتاق انتظار', path: '/classroom/[sessionId] · awaiting admission', role: 'student',
  n: { goal: 'Keep a student calm and useful while the teacher admits them.', pts: ['Clear status and queue position instead of a spinner alone.', 'Revise last session’s words while waiting (flashcard).', 'Device re-check and leave are always available.'], add: ['Flashcard revision from the word bank.'] }
}, ctx => {
  const flip = ui('flip') === '1';
  return `<div class="app room" style="grid-template-rows:auto minmax(0,1fr)">${rtop({ role: 'student' }, ctx)}
  <div style="display:grid;place-items:center;padding:20px;overflow:auto" data-scroll="wait"><div class="col gap-l" style="width:100%;max-width:560px;align-items:center;text-align:center">
    <div style="width:min(300px,70%);aspect-ratio:4/3;position:relative">${rtile({ n: 'نیما احمدی', tc: '#3D5A4E' }, { role: 'none', style: 'position:absolute;inset:0' })}</div>
    <div class="col gap-s" data-wf="Status + position"><h1 class="h2" style="color:var(--stext)">منتظر پذیرش استاد هستید</h1><p style="color:var(--smuted)">استاد اتاق انتظار را فعال کرده است. به‌محض پذیرش، خودکار وارد کلاس می‌شوید.</p><div class="row gap-s" style="justify-content:center"><span class="rchip">${ic('users', 's')}نفر دوم در صف</span><span class="rchip">${ic('mic', 's')}میکروفون آماده</span></div></div>
    <div class="card col gap-m" style="width:100%;text-align:start" data-wf="While you wait · flashcard revision">
      <div class="row between"><b class="sm">تا آن موقع: مرور واژه‌های جلسهٔ ۶</b><span class="xs mut">۲ از ۸</span></div>
      <button type="button" class="col gap-xs" style="align-items:center;padding:28px;border-radius:14px;background:var(--paper);width:100%" ${setA('flip=' + (flip ? '0' : '1'))}>${flip ? '<span class="h2">کارت پرواز</span><span class="sm mut">Have your boarding pass ready.</span>' : '<span class="lat" style="font-size:28px;font-weight:600;color:var(--ink)">boarding pass</span><span class="xs mut">برای دیدن معنی بزنید</span>'}</button>
      <div class="row gap-s"><button type="button" class="btn sec sm grow">بلد نبودم</button><button type="button" class="btn soft sm grow">بلد بودم</button></div>
    </div>
    <div class="row gap-s"><a class="btn sec" style="background:var(--tile-2);color:var(--stext);border-color:transparent" ${go('prejoin')}>بررسی دوباره دستگاه‌ها</a><a class="btn bad-o" ${go('dash-student')}>خروج</a></div>
  </div></div></div>`;
});

/* ---------- live: student ---------- */
page('class-live-student', {
  g: 'Live classroom', en: 'Live class — student', fa: 'کلاس زنده · زبان‌آموز', path: '/classroom/[sessionId]', role: 'student',
  n: { goal: 'Let a student see, hear, speak, ask and save what they learn without hunting for controls.', pts: ['Meet’s familiar centre control bar, but labelled, with a Persian-first right-to-left order.', 'Classroom signals instead of emoji: “Got it”, “Repeat”, “Slower”, “Question”, “Bravo”.', 'Teacher-pinned words appear in chat as cards with one-tap “save to my words”.', 'Top bar shows the lesson agenda, so students know where the class is.', 'Phone: speaker view with self-view PIP and a filmstrip; chat, people and words open as bottom sheets.'], add: ['Agenda bar, signal reactions, word cards, captions (optional).'] }
}, ctx => room(ctx, { role: 'student', panel: 'chat', cc: '1', stage: galleryStage('student'), wf: '' }));

/* ---------- live: teacher ---------- */
page('class-live-teacher', {
  g: 'Live classroom', en: 'Live class — teacher', fa: 'کلاس زنده · استاد', path: '/classroom/[sessionId] · host', role: 'teacher',
  n: { goal: 'Give the teacher control of the room and a live picture of who is speaking and who is not.', pts: ['People panel combines waiting room, lock, mute all, hand queue and per-student mic/camera permission (all existing features).', 'Talk-time balance: thin bar on every tile and a sorted chart in the panel; students under 5% get an “Invite” button.', 'Hover a tile for quick mic/camera/remove actions.', 'Breakouts and synced media are one tap from the control bar.'], add: ['Talk-time measurement (can be derived from WebRTC audio levels already sampled for the speaker ring).'] }
}, ctx => room(ctx, { role: 'teacher', panel: 'people', stage: galleryStage('teacher') }));

/* ---------- tools: whiteboard & synced media ---------- */
page('class-tools', {
  g: 'Live classroom', en: 'Whiteboard & synced media', fa: 'وایت‌برد و پخش هم‌زمان', path: '/classroom-tools-preview', role: 'teacher',
  n: { goal: 'Focus the class on the board or on a listening track while faces stay visible.', pts: ['Focus layout: board or player takes the stage, a filmstrip keeps everyone visible.', 'Board tools on the inline-start edge; “Clear all” stays teacher-only, as in the current build.', 'Synced player shows “playing for everyone” and who is listening; students cannot scrub.'], add: [] }
}, ctx => {
  const tool = ui('tool', 'board');
  const toggle = `<div style="position:absolute;top:12px;inset-inline-end:12px;z-index:3">${segc([['board', 'وایت‌برد'], ['media', 'شنیداری هم‌زمان']], tool, 'tool')}</div>`;
  const board = `<div class="board" data-wf="Whiteboard · tools, teacher-only clear">${toggle}
    <div class="btools" role="toolbar" aria-label="ابزار وایت‌برد">${[['pen', 'قلم', 1], ['hilite', 'هایلایت'], ['type', 'متن'], ['shape', 'شکل'], ['eraser', 'پاک‌کن'], ['undo', 'برگشت']].map(([i, t, a]) => `<button type="button" class="${a ? 'on' : ''}" aria-label="${t}">${ic(i)}</button>`).join('')}<span class="hr" style="margin:4px"></span>${['#0B2340', '#0E7A70', '#D92D20'].map(c => `<button type="button" aria-label="رنگ"><span class="swatch" style="background:${c}"></span></button>`).join('')}<button type="button" aria-label="پاک کردن همه (فقط استاد)" style="color:var(--bad)">${ic('trash')}</button></div>
    <div class="col gap-m ltr" style="position:absolute;inset:56px 90px 40px 40px;font-family:var(--fd);direction:ltr;text-align:left">
      <span style="font-size:clamp(20px,2.4cqw,30px);font-weight:600">At the airport</span>
      <span style="font-size:clamp(16px,1.8cqw,22px)">Before you fly, you <span class="hl">check in</span> and get your <span class="hl">boarding pass</span>.</span>
      <span style="font-size:clamp(14px,1.5cqw,19px);color:#526372">layover = a stop between two flights · itinerary = the full plan</span>
      <svg viewBox="0 0 300 80" style="width:min(300px,50%);height:auto;stroke:#0E7A70;fill:none;stroke-width:3;stroke-linecap:round" aria-hidden="true"><path d="M10 60 C 80 10, 160 10, 230 50"/><path d="M215 38 L232 51 L212 58"/></svg>
      <span style="font-size:clamp(14px,1.5cqw,19px)">Q: How long was your last <u>layover</u>?</span>
    </div>
    <div class="row gap-s xs" style="position:absolute;bottom:12px;inset-inline-start:14px;color:#526372">${av('مریم صالحی', 's')}مریم صالحی در حال نوشتن…</div>
  </div>`;
  const playing = ui('mp', '1') === '1';
  const media = `<div class="board" style="background:var(--tile);color:var(--stext);display:grid;place-items:center" data-wf="Synced player · same position for everyone">${toggle}
    <div class="col gap-l" style="width:min(640px,90%)"><div class="row gap-m"><span class="ico l" style="background:var(--tile-2);color:var(--teal-l)">${ic('audio', 'l')}</span><div class="col" style="gap:0"><b class="lat ltr" style="font-size:20px;text-align:right">Unit 7 · At the airport</b><span style="color:var(--smuted)" class="sm">${pill(ic('users', 's') + 'برای ۹ نفر هم‌زمان پخش می‌شود', 'teal')}</span></div></div>
    <div class="wave" style="height:90px" aria-hidden="true">${Array.from({ length: 64 }, (_, j) => `<i class="${j < 26 ? 'p' : ''}" style="height:${18 + Math.round(Math.abs(Math.sin(j * 1.3) * Math.cos(j * .4)) * 80)}%;${j >= 26 ? 'background:var(--sline)' : 'background:var(--teal-l)'}"></i>`).join('')}</div>
    <div class="row gap-m"><button type="button" class="cb act" ${setA('mp=' + (playing ? '0' : '1'))} aria-label="${playing ? 'توقف برای همه' : 'پخش برای همه'}"><span class="k" style="width:56px;height:56px">${ic(playing ? 'pause' : 'play')}</span></button><span class="num" style="color:var(--smuted)">۱:۴۲ / ۴:۱۲</span><span class="ms-auto sm" style="color:var(--smuted)">زبان‌آموزان فقط می‌شنوند؛ کنترل دست استاد است.</span></div></div>
  </div>`;
  const stage = ctx2 => `${ctx2.dev === 'mobile' ? '' : `<div class="strip" style="height:96px" data-wf="Filmstrip · faces stay visible">${PPL.map(p => rtile(p, { role: 'teacher', small: 1 })).join('')}</div>`}${tool === 'board' ? board : media}${ctx2.dev === 'mobile' ? `<div class="strip">${PPL.map(p => rtile(p, { role: 'teacher', small: 1 })).join('')}</div>` : ''}`;
  return room(ctx, { role: 'teacher', panel: 'none', view: 'board', stage });
});

/* ---------- breakout ---------- */
page('breakout', {
  g: 'Live classroom', en: 'Breakout groups', fa: 'گروه‌های کوچک', path: '/classroom/[sessionId] · breakout', role: 'teacher',
  n: { goal: 'Run timed pair and group speaking tasks, the core of a language lesson.', pts: ['Teacher overview: every group with its members, who is talking, a help flag, “Join group”, a shared timer (+2 min) and a broadcast message.', 'Student view: group banner with countdown, task card with target words, “Call teacher”.', 'Switch views with the toggle above the stage.'], add: ['Timer, task card, broadcast and call-teacher on top of the existing breakout start/end.'] }
}, ctx => {
  const v = ui('bo', 'teacher');
  const sw2 = `<div style="display:flex;justify-content:center">${segc([['teacher', 'نمای استاد'], ['student', 'نمای زبان‌آموز']], v, 'bo')}</div>`;
  const task = `<div class="card col gap-s" style="color:var(--text)" data-wf="Task card"><span class="xs tl m6">${ic('note', 's')} تمرین گروهی · ۶ دقیقه</span><b class="lat ltr" style="font-size:17px;text-align:left">Plan a 3-day trip together. Agree on one itinerary.</b><div class="row wrap-r gap-xs">${['itinerary', 'layover', 'check in', 'boarding pass'].map(w => `<span class="pill teal lat ltr">${w}</span>`).join('')}</div><span class="xs mut">بعد از پایان زمان، یک نفر از هر گروه برنامه را برای کلاس تعریف می‌کند.</span></div>`;
  const groups = [[1, ['سارا کریمی', 'نیما احمدی', 'کیان صادقی'], 'سارا', 0], [2, ['مهسا رضایی', 'آرش محمدی', 'ترانه موسوی'], 'آرش', 1], [3, ['الهام شریفی', 'پارسا نوری'], 'الهام', 0]];
  const teacherStage = c => `${sw2}<div class="row wrap-r gap-s" style="justify-content:space-between" data-wf="Breakout controls · timer, broadcast, end">
      <span class="rchip">${ic('timer')}<b class="num">۰۴:۳۲</b> مانده</span><button type="button" class="btn sm onnavy">+۲ دقیقه</button>
      <label class="grow" style="min-width:200px;max-width:440px"><span class="sr">پیام به همه</span><input class="inp" style="height:38px;background:var(--tile);border-color:var(--sline);color:var(--stext)" placeholder="پیام به همهٔ گروه‌ها، مثلاً: یک دقیقه مانده"></label>
      <button type="button" class="btn sm bad">پایان گروه‌ها</button></div>
    <div class="g" style="--c:3;--ct:${c.dev === 'tablet' && V.orient !== 'l' ? 1 : 3};--cm:1;flex:1;min-height:0;overflow:auto;gap:12px" data-wf="Group cards · who is talking, help flag, join">${groups.map(([n, mem, talk, help]) => `<div class="col gap-s" style="background:var(--tile);border-radius:16px;padding:12px;border:2px solid ${help ? 'var(--hand)' : 'transparent'}"><div class="row between"><b>گروه ${fa(n)}</b>${help ? `<span class="pill" style="background:var(--hand);color:#2A1E00">${ic('hand', 's')}کمک می‌خواهند</span>` : `<span class="xs" style="color:var(--smuted)">${ic('vol', 's')} ${talk} در حال صحبت</span>`}</div><div style="display:grid;grid-template-columns:repeat(${mem.length > 2 ? 3 : 2},minmax(0,1fr));gap:6px">${mem.map(nm => rtile(PPL.find(p => p.n === nm) || { n: nm }, { role: 'none', small: 1, style: 'aspect-ratio:1;' + (nm.startsWith(talk) ? 'box-shadow:inset 0 0 0 3px var(--teal-l)' : '') })).join('')}</div><button type="button" class="btn sm onnavy block">${ic('door', 's')}ورود به گروه</button></div>`).join('')}</div>
    <div class="d-only" style="max-width:520px">${task}</div>`;
  const studentStage = c => `${sw2}<div class="row gap-s wrap-r" style="background:var(--teal-l);color:#05211D;border-radius:12px;padding:10px 14px" data-wf="Group banner · countdown"><b>شما در گروه ۱ هستید</b><span class="sm">با سارا کریمی و کیان صادقی</span><span class="ms-auto row gap-xs m6">${ic('timer', 's')}<span class="num">۰۴:۳۲</span></span></div>
    <div style="display:grid;grid-template-columns:${c.dev === 'mobile' ? '1fr' : 'minmax(0,1.6fr) minmax(0,1fr)'};gap:12px;flex:1;min-height:0">
      <div class="gal" style="--gc:${c.dev === 'mobile' ? 1 : 2}">${[PPL[2], PPL[1], PPL[6]].map(p => rtile(p, { role: 'student' })).join('')}</div>
      <div class="col gap-s" style="overflow:auto">${task}<div class="card s row gap-s" style="color:var(--text)">${av('مریم صالحی', 's')}<span class="sm grow"><b>پیام استاد:</b> <span class="lat ltr">One minute left!</span></span></div><button type="button" class="btn block" style="background:var(--hand);color:#2A1E00">${ic('hand', 's')}صدا زدن استاد</button></div>
    </div>`;
  return room(ctx, { role: v, panel: 'none', breakout: 1, stage: c => v === 'teacher' ? teacherStage(c) : studentStage(c) });
});

/* ---------- after class ---------- */
page('class-summary', {
  g: 'Live classroom', en: 'After-class summary', fa: 'خلاصهٔ بعد از کلاس', path: '/classroom/[sessionId] · ended', role: 'student',
  n: { goal: 'Close the loop: what I did, what I saved, what is due, when is next.', pts: ['Attendance minutes come from the join/leave log the system already records.', 'Saved words, homework and next session are one tap away.', 'A one-tap rating with quick tags gives the institute session-quality feedback.'], add: ['Whole screen is new; today the student returns to the dashboard.'] }
}, ctx => {
  const r = +ui('rate', '0');
  return pub('', `<section class="sect s"><div class="wrap" style="max-width:880px"><div class="col gap-l">
    <div class="col gap-s" style="align-items:center;text-align:center"><span class="ico l ok" style="width:64px;height:64px;border-radius:50%">${ic('check', 'xl')}</span><h1 class="h1">جلسهٔ ۷ تمام شد</h1><p class="mut">انگلیسی عمومی ۳ · مریم صالحی · ۱۸:۰۰ تا ۱۹:۳۰</p></div>
    <div class="g" style="--c:3;--ct:3;--cm:1" data-wf="Your session in numbers">${kpi('مدت حضور شما', '۸۸ <small>دقیقه</small>', 'ثبت پیشنهادی: حاضر', 'clock', 'ok')}${kpi('صحبت شما', '۹ <small>دقیقه</small>', 'بیشتر از جلسهٔ قبل', 'chat')}${kpi('واژه‌های ذخیره‌شده', '۵', 'در «واژه‌های من»', 'words', 'navy')}</div>
    <div class="split" style="--aside:340px;--aside-t:300px">
      <div class="card col gap-m" data-wf="Saved words"><div class="row between"><b class="h3">واژه‌های امروز</b><a class="lnk sm" ${go('learn')}>مرور با فلش‌کارت</a></div><div class="row wrap-r gap-s">${['itinerary', 'layover', 'boarding pass', 'check in', 'jet lag'].map(w => `<span class="pill navy lat ltr" style="height:32px;font-size:14px;padding-inline:12px">${w}</span>`).join('')}</div></div>
      <div class="col gap-m"><div class="card col gap-s" data-wf="Homework + next session"><b class="h4">تکلیف این جلسه</b><a class="row gap-s" ${go('homework')}>${ic('inbox', 's')}<span class="grow sm m6 lat ltr" style="text-align:right">Writing · Plan your dream trip</span>${pill('مهلت ۳ روز', 'warn')}</a><div class="hr"></div><b class="h4">جلسهٔ بعد</b><span class="sm row gap-s">${ic('cal', 's')}دوشنبه ۲۷ مهر · ۱۸:۰۰</span></div></div>
    </div>
    <div class="card col gap-m" style="align-items:center;text-align:center" data-wf="One-tap rating"><b class="h3">جلسهٔ امروز چطور بود؟</b><div class="row gap-xs">${[1, 2, 3, 4, 5].map(i => `<button type="button" class="btn ghost ic" ${setA('rate=' + i)} aria-label="${fa(i)} ستاره" style="color:${i <= r ? '#E2A429' : 'var(--line)'}">${ic('star', 'l fill')}</button>`).join('')}</div>${r ? chips([['a', 'صدا و تصویر خوب بود'], ['b', 'گروه‌ها مفید بود'], ['c', 'سرعت زیاد بود'], ['d', 'مشکل اتصال داشتم']], ui('rt', ''), 'rt') : '<span class="sm mut">برای انتخاب بزنید</span>'}</div>
    <div class="row wrap-r gap-s" style="justify-content:center"><a class="btn pri" ${go('dash-student')}>بازگشت به داشبورد</a><a class="btn sec" ${go('homework')}>دیدن تکلیف</a></div>
  </div></div></section>`, { nofoot: true });
});

/* ---------- removed ---------- */
page('removed', {
  g: 'Live classroom', en: 'Removed from class', fa: 'خروج اجباری از کلاس', path: '/classroom/removed', role: 'student',
  n: { goal: 'Explain plainly what happened and where to go next.', pts: ['Keeps the existing copy; adds a support route if the student thinks it was a mistake.'], add: [] }
}, () => `<div class="app" style="display:grid;place-items:center;background:var(--paper);padding:20px;height:100%"><div class="card raise col gap-m" style="max-width:480px;width:100%;align-items:center;text-align:center;padding:36px 28px" data-wf="Explain + next step">
  <span class="ico l bad" style="width:64px;height:64px;border-radius:50%">${ic('door', 'xl')}</span><h1 class="h2">از کلاس خارج شدید</h1><p class="mut">استاد شما را از جلسه حذف کرد. دیگر به صدا، تصویر و محتوای در حال پخش دسترسی ندارید.</p>
  <a class="btn pri block" ${go('dash-student')}>بازگشت به کلاس‌ها</a><p class="xs mut">اگر فکر می‌کنید اشتباهی رخ داده، با پذیرش تماس بگیرید: <b>[شمارهٔ تماس]</b></p></div></div>`);
