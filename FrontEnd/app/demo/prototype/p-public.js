/* p-public.js — overview doc, public website and account pages */

/* ---------- overview (viewer document, English) ---------- */
page('overview', { g: 'Overview', en: 'Research & design system', fa: 'پژوهش و سیستم طراحی', kind: 'doc', path: 'start here' }, () => {
  const sw = (n, v, d) => `<div class="sw"><i style="background:${v}"></i><b>${n}</b><span>${v}</span><em>${d}</em></div>`;
  const yes = '<span class="y">●</span>', no = '<span class="no">—</span>';
  return `<style>
  .vdoc{line-height:1.6}
  .vdoc h1{font-family:"Literata",Georgia,serif;font-size:40px;line-height:1.15;margin:0 0 10px;letter-spacing:-.01em;text-wrap:balance}
  .vdoc h2{font-size:20px;margin:44px 0 12px;letter-spacing:-.01em}
  .vdoc p{max-width:72ch;color:var(--v-fg)}
  .vdoc .lede{font-size:17px;color:var(--v-muted);max-width:70ch}
  .vdoc .grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(250px,1fr));gap:14px}
  .vdoc .box{background:var(--v-panel);border:1px solid var(--v-line);border-radius:14px;padding:16px 18px}
  .vdoc .box h3{font-size:14.5px;margin:0 0 6px}
  .vdoc .box p{font-size:13.5px;margin:0;color:var(--v-muted)}
  .vdoc .box .so{font-size:13px;margin-top:8px;color:var(--v-fg)}
  .vdoc .box .so b{color:var(--v-accent)}
  .vdoc .tw{overflow-x:auto;border:1px solid var(--v-line);border-radius:14px;background:var(--v-panel)}
  .vdoc table{border-collapse:collapse;width:100%;min-width:720px;font-size:13.5px}
  .vdoc th,.vdoc td{text-align:left;padding:10px 14px;border-bottom:1px solid var(--v-line);vertical-align:top}
  .vdoc th{font-size:12px;letter-spacing:.06em;text-transform:uppercase;color:var(--v-muted);font-weight:600}
  .vdoc tr:last-child td{border-bottom:0}
  .vdoc td:last-child{background:var(--v-accent-soft)}
  .vdoc .y{color:var(--v-accent)} .vdoc .no{color:var(--v-muted)}
  .vdoc .sws{display:grid;grid-template-columns:repeat(auto-fill,minmax(150px,1fr));gap:10px}
  .vdoc .sw{display:grid;grid-template-columns:36px 1fr;gap:0 10px;align-items:center;font-size:12.5px;background:var(--v-panel);border:1px solid var(--v-line);border-radius:12px;padding:10px}
  .vdoc .sw i{grid-row:1/4;width:36px;height:36px;border-radius:9px;border:1px solid rgba(0,0,0,.08)}
  .vdoc .sw span{font-family:var(--v-mono);font-size:11px;color:var(--v-muted)} .vdoc .sw em{font-style:normal;color:var(--v-muted);font-size:11.5px}
  .vdoc .bp{display:grid;grid-template-columns:repeat(auto-fit,minmax(220px,1fr));gap:14px}
  .vdoc .bp .box b{font-family:var(--v-mono);font-size:12px;color:var(--v-accent)}
  .vdoc ul{padding-left:20px;margin:0} .vdoc li{margin:4px 0;max-width:80ch}
  .vdoc .src li{font-size:13px}
  .vdoc a{color:var(--v-accent)}
  .vdoc .start{display:flex;gap:10px;flex-wrap:wrap;margin-top:18px}
  .vdoc .start a{display:inline-flex;align-items:center;height:36px;padding:0 14px;border-radius:9px;border:1px solid var(--v-line);background:var(--v-panel);color:var(--v-fg);text-decoration:none;font-weight:500}
  .vdoc .start a:first-child{background:var(--v-accent);border-color:var(--v-accent);color:#fff}
  .vdoc .sample{height:auto;overflow:visible;border-radius:14px;border:1px solid var(--v-line);padding:20px}
  </style>
  <h1>A new design for every tobe page</h1>
  <p class="lede">${ORDER.length - 1} screens covering the public website, sign-in, the live classroom and the student, teacher, staff, director and developer dashboards. Every screen has a desktop, tablet and mobile layout, a wireframe view and a clickable prototype. The brand stays navy and teal with Literata; layout, hierarchy, the classroom and the hero are new.</p>
  <div class="start"><a href="#home">Open the home page</a><a href="#class-live-teacher">Live classroom (teacher)</a><a href="#dash-student">Student dashboard</a><a href="#dash-staff">Staff dashboard</a></div>

  <h2>What the research says</h2>
  <div class="grid">
    <div class="box"><h3>British Council English Online</h3><p>Small level-matched groups (up to about 10), pre- and post-class activities, camera and mic on for the whole class, AI speaking practice. Works on desktop, laptop and tablet in landscape.</p><p class="so"><b>So:</b> the classroom is built for talking, with surfaces before and after class, and a tablet-landscape layout.</p></div>
    <div class="box"><h3>Google Meet</h3><p>Dark stage, centred control bar, one side panel for people, chat and activities, hand raise, layouts (auto/tiled/spotlight), and Gemini notes and catch-up at the bottom corner.</p><p class="so"><b>So:</b> keep the control placement people already know, then add teaching tools Meet does not have.</p></div>
    <div class="box"><h3>Skyroom</h3><p>Persian-first, browser-based, whiteboard, file and screen sharing, cloud recording and Q&amp;A. Built for webinars up to thousands of people, and the interface feels dated.</p><p class="so"><b>So:</b> stay Persian-first and RTL, but design a 10-person speaking room, not a webinar hall.</p></div>
    <div class="box"><h3>Preply classroom</h3><p>Whiteboard, spotlight or grid layouts, words from chat saved into spaced-repetition flashcards, homework, vocabulary and notes in one place.</p><p class="so"><b>So:</b> teacher-pinned words go into each student’s word bank.</p></div>
    <div class="box"><h3>Language-teaching practice</h3><p>Goethe-Institut, MacEwan and Tri-C guidance: breakout rooms raise student talk time; good lessons alternate whole-class input, timed pair or group tasks, and a whole-class wrap-up.</p><p class="so"><b>So:</b> lesson agenda in the top bar, breakouts with timer and task card, talk-time balance for the teacher.</p></div>
    <div class="box"><h3>Language-school websites</h3><p>A free level test is the strongest lead magnet. Explain CEFR levels as “can do” statements, show capacity on schedules, and show prices openly.</p><p class="so"><b>So:</b> the hero CTA is placement, a CEFR ladder replaces jargon, seats-left and fees are on every card.</p></div>
  </div>

  <h2>One step above Meet and Skyroom</h2>
  <div class="tw"><table><thead><tr><th>Capability</th><th>Google Meet</th><th>Skyroom</th><th>tobe classroom</th></tr></thead><tbody>
    <tr><td>Built for</td><td>Meetings</td><td>Webinars, up to thousands</td><td>Language classes of up to 10</td></tr>
    <tr><td>Lesson agenda with progress in the top bar</td><td>${no}</td><td>${no}</td><td>${yes} Teacher’s plan: warm-up → input → practice → groups → wrap-up <i>(new)</i></td></tr>
    <tr><td>Talk-time balance per student</td><td>${no}</td><td>${no}</td><td>${yes} Teacher sees who has barely spoken and invites them <i>(new)</i></td></tr>
    <tr><td>Reactions</td><td>Emoji</td><td>${no}</td><td>${yes} Classroom signals: “Got it”, “Repeat”, “Slower”, “Question”</td></tr>
    <tr><td>Vocabulary capture</td><td>${no}</td><td>${no}</td><td>${yes} Pinned words with IPA and meaning → personal word bank <i>(new)</i></td></tr>
    <tr><td>Synced listening audio/video</td><td>Share a tab with audio</td><td>Share files</td><td>${yes} Play, pause and seek for everyone (already built)</td></tr>
    <tr><td>Breakout groups</td><td>${yes}</td><td>Limited</td><td>${yes} Timer, task card, broadcast, “Call teacher”, teacher hops between groups</td></tr>
    <tr><td>Waiting room, lock, mute all, remove</td><td>${yes}</td><td>${yes}</td><td>${yes} Already built; now in one People panel</td></tr>
    <tr><td>Per-student mic/camera permission</td><td>Host controls</td><td>Presenter roles</td><td>${yes} Allow/deny per student, request-to-speak (already built)</td></tr>
    <tr><td>Pre-join check</td><td>${yes}</td><td>Basic</td><td>${yes} Mic meter, speaker test, network check, plus today’s agenda and homework</td></tr>
    <tr><td>After class</td><td>Notes (Gemini)</td><td>Recording</td><td>${yes} Summary: attendance minutes, words saved, homework, next session, rating <i>(new)</i></td></tr>
  </tbody></table></div>

  <h2>Principles</h2>
  <div class="grid">
    <div class="box"><h3>Persian first</h3><p>RTL by default with logical properties, Persian digits and Jalali dates. English text (course names, words on the board) is set in Literata and isolated LTR, so the same screens mirror cleanly for the English locale.</p></div>
    <div class="box"><h3>One primary action per screen</h3><p>Placement on the public site, “Join class” on the student home, “Start live session” for teachers, “Admit / Enroll” for staff. Everything else is secondary.</p></div>
    <div class="box"><h3>State you can see</h3><p>Seats-left bars, payment and enrollment status pills, live dots, due-date countdowns. Semantic colours stay separate from the brand teal.</p></div>
    <div class="box"><h3>Same component, every size</h3><p>Tables become stacked cards, the sidebar becomes an icon rail and then bottom tabs, side panels become bottom sheets. Nothing is hidden on mobile, only re-arranged.</p></div>
    <div class="box"><h3>Dark stage, light desk</h3><p>The classroom uses a dark stage so faces and the whiteboard stand out. Every other page is light and calm.</p></div>
  </div>

  <h2>Breakpoints</h2>
  <div class="bp">
    <div class="box"><b>Desktop · ≥ 1200 px</b><p>Full public nav; 264 px sidebar; classroom side panel docked; 3–4 column grids; tables.</p></div>
    <div class="box"><b>Tablet · 640–1199 px</b><p>834 portrait and 1112 landscape. Condensed nav with menu; 80 px icon rail; classroom panel floats over the stage; 2-column grids.</p></div>
    <div class="box"><b>Mobile · &lt; 640 px</b><p>390 px reference. Logo and menu sheet; app bar with bottom tabs and a More sheet; classroom speaker view with filmstrip and bottom sheets; tables as cards; sticky bottom CTAs.</p></div>
  </div>

  <h2>Tokens</h2>
  <div class="sws">${sw('Ink', '#0B2340', 'Headings, footer, dark surfaces')}${sw('Navy', '#16395F', 'B-band levels, charts')}${sw('Teal', '#0E7A70', 'Primary action')}${sw('Teal soft', '#DDF1EC', 'Selected states')}${sw('Paper', '#F4F6F6', 'App background')}${sw('Line', '#DAE2E4', 'Borders')}${sw('Muted', '#526372', 'Secondary text')}${sw('Live', '#D92D20', 'Live, leave, errors')}${sw('Stage', '#07121C', 'Classroom')}${sw('Hand', '#F2B13A', 'Raised hand')}</div>
  <p style="margin-top:14px">Type: <b>Vazirmatn</b> for all Persian UI (300–900), <b>Literata</b> for Latin display: the wordmark, CEFR codes, course names in English and text on the whiteboard. Base 15 px desktop, 16 px inputs on phones, 44 px minimum touch targets.</p>
  <div class="scr sample" lang="fa" dir="rtl"><div class="col gap-m">
    <div class="row wrap-r gap-s"><button class="btn pri" type="button">تعیین سطح رایگان</button><button class="btn sec" type="button">دیدن دوره‌ها</button><button class="btn soft" type="button">${ic('plus')}افزودن</button><button class="btn dark" type="button">ورود به کلاس</button><button class="btn bad-o" type="button">لغو</button></div>
    <div class="row wrap-r gap-s">${['Pre-A1', 'A1', 'A2', 'B1', 'B2+', 'C1'].map(l => lvl(l)).join('')}${pill('فعال', 'ok', true)}${pill('در انتظار پرداخت', 'warn')}${pill('معوق', 'bad')}${pill('زنده', 'live', true)}${pill('پیش‌نویس')}${pill('۳ جای خالی', 'teal')}</div>
    <div class="row wrap-r gap-s">${chips([['all', 'همه'], ['on', 'آنلاین'], ['g', 'گروهی'], ['p', 'خصوصی']], 'on')}</div>
    <div class="fgrid" style="max-width:640px">${fld('شماره موبایل', inp('۰۹۱۲۱۲۳۴۵۶۷'), 'برای هماهنگی تعیین سطح تماس می‌گیریم.')}${fld('سطح فعلی', sel(['نمی‌دانم', 'A1', 'A2', 'B1', 'B2', 'C1']))}</div>
  </div></div>

  <h2>New in this design (needs backend work)</h2>
  <ul>
    <li><b>Classroom:</b> lesson agenda, talk-time balance, vocabulary pins and word bank, optional live captions, post-class summary and rating.</li>
    <li><b>Site:</b> 3-step placement request (same fields, front-end only), CEFR ladder, seats-left on schedule and course pages.</li>
    <li><b>Dashboards:</b> class workspace tabs (front-end only), global search, notifications dropdown, kanban view for placement requests.</li>
    <li>Everything else maps to features that already exist in the code (see <code>FEATURES_FA.md</code>).</li>
  </ul>

  <h2>Sources</h2>
  <ul class="src">
    <li><a href="https://learnenglish.britishcouncil.org/online-courses/live-online-classes">British Council — Live online classes</a> · <a href="https://englishonline.britishcouncil.org/apac/">English Online (APAC)</a> · <a href="https://www.britishcouncil.pt/en/english/online/lower-secondary-online">British Council Portugal — technical requirements</a></li>
    <li><a href="https://chromeunboxed.com/google-meet-makes-its-gemini-ai-assistant-way-easier-to-find-on-the-web/">Google Meet moves Ask Gemini (2026)</a> · <a href="https://hub.sync.logitech.com/learn/post/presenting-dynamic-tiles-layouts-and-companion-mode-new-innovative-y9SyFF3lD6ojOuo">Dynamic tiles, layouts and companion mode</a></li>
    <li><a href="https://blog.faradars.org/اسکای-روم-از-صفر-تا-صد/">Faradars — Skyroom guide</a> · <a href="https://digiato.com/iran-technology-news/advantages-online-class-skyroom">Digiato — Skyroom online classes</a></li>
    <li><a href="https://help.preply.com/en/articles/4182374-preply-space">Preply Space</a> · <a href="https://help.preply.com/en/articles/4182666-preply-classroom-a-student-s-guide">Preply classroom: a student’s guide</a></li>
    <li><a href="https://www.goethe.de/ins/ca/en/spr/unt/mag/21929056.html">Goethe-Institut — Online teaching tools</a> · <a href="https://roam.macewan.ca/items/78426de9-fa5b-4e4f-a969-48fbf7d268fc">MacEwan — Breakout rooms</a> · <a href="https://tri-c.edu/corporatecollege/register-for-classes/virtual-classroom/best-practices.html">Tri-C — Virtual classroom best practices</a></li>
    <li><a href="https://beohosting.com/en/blog/how-to-build-a-language-school-website">How to build a language school website</a></li>
  </ul>`;
});

/* ---------- shared public blocks ---------- */
function courseCard(c) {
  const t = c.t.map(i => D.teachers[i].n);
  return `<a class="ccard" ${go('course')}>
    <div class="row between">${lvl(c.l)}${c.open ? pill(`${fa(c.open)} کلاس در حال ثبت‌نام`, 'ok', true) : pill('ظرفیت این ترم تکمیل', 'out')}</div>
    <div class="col gap-xs" style="gap:2px"><h3 class="h3">${c.fa}</h3><div class="en">${c.en}</div></div>
    <div class="meta"><span>${ic('cal')}${fa(c.s)} جلسه</span><span>${ic('clock')}${fa(c.m)} دقیقه</span><span>${ic('users')}تا ${fa(c.cap)} نفر</span></div>
    <div class="hr"></div>
    <div class="row between"><span class="row gap-s" style="min-width:0">${avs(t)}<span class="xs mut" style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${t[0]}${t.length > 1 ? ' و …' : ''}</span></span><span class="price num">${rial(c.fee)}</span></div>
  </a>`;
}
function teacherCard(t, i) {
  return `<a class="tcard" ${go('teacher')}>
    ${ph('عکس استاد', '', 'user')}
    <div class="tb"><div class="row between"><h3 class="h3">${t.n}</h3><span class="row gap-xs sm m6">${ic('star', 's fill')}<span class="num">${fa(t.r)}</span><span class="xs mut">(${fa(t.rc)})</span></span></div>
    <p class="sm mut">${t.tag}</p>
    <div class="row wrap-r gap-s"><span class="pill navy">${t.lang}</span><span class="pill out ltr">${t.lv}</span><span class="pill out">${fa(t.y)} سال سابقه</span></div>
    <div class="xs mut">${t.modes.join(' · ')}</div></div>
  </a>`;
}
const CANDO = [
  ['A1', 'مبتدی', 'خودتان را معرفی کنید و جمله‌های سادهٔ روزمره را بفهمید.'],
  ['A2', 'مقدماتی', 'دربارهٔ کار، خرید و برنامهٔ روزانه گفت‌وگوی کوتاه داشته باشید.'],
  ['B1', 'متوسط', 'در سفر از پس کارها برآیید و تجربه‌ها و برنامه‌هایتان را تعریف کنید.'],
  ['B2', 'فوق‌متوسط', 'با اهل زبان روان گفت‌وگو کنید و متن‌های کاری‌تان را بفهمید.'],
  ['C1', 'پیشرفته', 'در محیط دانشگاهی و کاری دقیق و منعطف بنویسید و صحبت کنید.'],
  ['C2', 'تسلط', 'تقریباً هر چیزی را که می‌شنوید یا می‌خوانید بی‌زحمت بفهمید.']
];
function review(n, txt, r = 5, meta = '') {
  return `<figure class="review"><div class="row between">${stars(r)}<span class="xs faint">${meta}</span></div><blockquote>«${txt}»</blockquote><figcaption class="row gap-s">${av(n, 's')}<span class="sm m6">${n.split(' ')[0]} ${n.split(' ')[1][0]}.</span></figcaption></figure>`;
}
const tile = (n, o = {}) => `<div class="tile${o.cam === false ? '' : ' cam'}${o.spk ? ' spk' : ''}" style="--tc:${o.tc || '#29465F'};--av:${avc(n)}">${o.cam === false ? `<span class="face">${n[0]}</span>` : ''}${o.hand ? `<span class="tbadge hand">${ic('hand', 's')}</span>` : o.muted ? `<span class="tbadge">${ic('micOff', 's')}</span>` : ''}<span class="tag">${o.spk ? ic('vol', 's') : ''}${n}</span></div>`;

/* ---------- home ---------- */
page('home', {
  g: 'Public site', en: 'Home', fa: 'خانه', path: '/', role: 'public',
  n: {
    goal: 'Turn a visitor into a placement request or a course view in one scroll.',
    pts: ['Hero states the offer (live classes of ≤10) and shows it: a live-class window replaces the old abstract panels.', 'Primary CTA is the free placement test; “See courses” is secondary. On phones a sticky bottom bar keeps both reachable.', 'CEFR ladder explains levels as can-do statements and links straight to filtered courses.', '“How it works” is a real four-step sequence, so it is numbered.'],
    add: ['New hero (the UI audit said the hero changes only on request; this redesign is that request).', 'This-week classes strip with seats left (data already exists in the schedule API).', 'Announcement bar above the header when staff schedule one (/dashboard/announcement-bars); it scrolls away and the header stays sticky.', 'FAQ preview: first five published questions, linking to /faq and /contact; hidden when none are published.']
  }
}, () => pub('home', `
  <section class="hero" data-wf="Hero · offer + placement CTA + live-class proof">
    <div class="wrap hgrid">
      <div class="col gap-l">
        <span class="eyebrow">${ic('sparkle', 's')}ثبت‌نام ترم پاییز ۱۴۰۵ باز است</span>
        <h1 class="h-xl">زبان را در کلاس زنده و <span class="hl">کم‌جمعیت</span> یاد بگیرید</h1>
        <p class="lead">کلاس‌های آنلاین حداکثر ۱۰ نفره با استاد، وایت‌برد مشترک و تمرین گروهی. با تعیین سطح رایگان شروع کنید و در پایان دوره گواهی قابل استعلام بگیرید.</p>
        <div class="row wrap-r gap-s m-col"><a class="btn pri lg" ${go('placement')}>تعیین سطح رایگان${ic('arrowL')}</a><a class="btn sec lg" ${go('courses')}>دیدن دوره‌ها</a></div>
        <div class="trust"><span>${ic('checkC', 's')}حداکثر ۱۰ نفر در هر کلاس</span><span>${ic('checkC', 's')}تعیین سطح ۲۰ دقیقه‌ای</span><span>${ic('checkC', 's')}گواهی با کد استعلام</span></div>
      </div>
      <div style="position:relative">
        <div class="hero-art" aria-hidden="true">
          <div class="ha-top">${pill('زنده', 'live', true)}<span class="lat ltr" style="color:inherit">General English · B1</span><span class="ms-auto row gap-xs">${ic('users', 's')}۸ از ۱۰</span><span class="num">۴۲:۱۳</span></div>
          <div class="ha-grid">
            <div class="ha-board"><span class="xs" style="color:#526372">وایت‌برد کلاس</span><b class="lat ltr" style="font-size:22px;font-weight:600">Present perfect continuous</b><p class="lat ltr" style="font-size:18px;line-height:1.6">I <span class="hl">have been learning</span> English <u>for</u> three years.</p><p class="lat ltr" style="font-size:15px;color:#526372">since 2023 · for 3 years · How long…?</p></div>
            ${tile('مریم صالحی', { spk: true, tc: '#335B78' })}${tile('سارا کریمی', { tc: '#4A4466', hand: true })}
            ${tile('نیما احمدی', { tc: '#3D5A4E' })}${tile('مهسا رضایی', { cam: false })}${tile('آرش محمدی', { tc: '#5A4A3E', muted: true })}
          </div>
          <div class="ha-bar"><span>${ic('mic', 's')}</span><span>${ic('video', 's')}</span><span>${ic('hand', 's')}</span><span>${ic('chat', 's')}</span><span class="r">${ic('phone', 's')}</span></div>
        </div>
        <div class="float-card dt-only" style="bottom:-22px;inset-inline-start:-26px">${ic('words', 'l')}<span class="col gap-xs" style="gap:0"><b>۶ واژهٔ تازه</b><span class="xs mut">در جلسهٔ امروز ذخیره شد</span></span></div>
      </div>
    </div>
  </section>

  <section class="sect" data-wf="CEFR ladder · can-do statements → filtered courses">
    <div class="wrap col gap-xl">
      <div class="row between wrap-r gap-l" style="align-items:flex-end"><div class="col gap-s"><span class="eyebrow lat ltr" style="align-self:flex-start">Common European Framework · CEFR</span><h2 class="h1">از کدام سطح شروع کنم؟</h2><p class="lead">سطح‌ها را با کاری که می‌توانید انجام دهید بشناسید. روی هر سطح بزنید تا دوره‌هایش را ببینید.</p></div><a class="btn sec" ${go('placement')}>مطمئن نیستم؛ تعیین سطح می‌خواهم</a></div>
      <div class="ladder">${CANDO.map(([l, n, p], i) => `<a class="rung" ${go('courses')} style="min-height:${170 + i * 26}px"><span class="rl" style="color:${i < 2 ? 'var(--teal-7)' : i < 4 ? 'var(--navy)' : 'var(--ink)'}">${l}</span><span class="rn">${n}</span><p>${p}</p><span class="rbar" style="background:${i < 2 ? 'var(--teal-l)' : i < 4 ? 'var(--navy-2)' : 'var(--ink)'};opacity:${.55 + i * .09}"></span></a>`).join('')}</div>
    </div>
  </section>

  <section class="sect" style="background:var(--card);border-block:1px solid var(--line)" data-wf="Courses this term · 4 cards with seats, fee, teacher">
    <div class="wrap col gap-l">
      <div class="row between wrap-r"><h2 class="h1">دوره‌های این ترم</h2><a class="lnk" ${go('courses')}>همهٔ ۸ دوره${ic('arrowL', 's')}</a></div>
      <div class="g" style="--c:4;--ct:2;--cm:1">${['ge-a1', 'ge-b1', 'ielts', 'speak'].map(id => courseCard(course(id))).join('')}</div>
    </div>
  </section>

  <section class="sect" data-wf="How it works · real 4-step sequence">
    <div class="wrap col gap-l">
      <h2 class="h1">از امروز تا اولین کلاس</h2>
      <div class="g" style="--c:4;--ct:2;--cm:1">${[['target', 'تعیین سطح رایگان', 'فرم کوتاه را پر کنید؛ همکاران ما برای آزمون ۲۰ دقیقه‌ای تماس می‌گیرند.'], ['users', 'انتخاب کلاس', 'کلاس هم‌سطح با ساعت مناسب و جای خالی را با کمک پذیرش انتخاب کنید.'], ['card', 'پرداخت شهریه', 'فاکتور در پنل شماست؛ با پرداخت، ثبت‌نام فعال می‌شود.'], ['video', 'ورود به کلاس زنده', 'از پنل یا پیامک یادآوری، یک کلیک تا کلاس فاصله دارید.']].map(([i, t, s], k) => `<div class="card col gap-s"><div class="row between"><span class="ico">${ic(i)}</span><span class="lat" style="font-size:34px;font-weight:600;color:var(--line)">${k + 1}</span></div><h3 class="h3">${t}</h3><p class="sm mut">${s}</p></div>`).join('')}</div>
    </div>
  </section>

  <section class="sect" style="background:var(--ink);color:#C9D7E4" data-wf="Classroom features · proof of the live-class promise">
    <div class="wrap split t-stack" style="--aside:520px">
      <div class="col gap-l"><span class="eyebrow" style="color:var(--teal-l)">کلاس آنلاین tobe</span><h2 class="h1" style="color:#fff">کلاسی که برای حرف‌زدن ساخته شده، نه برای جلسهٔ اداری</h2>
        <div class="g" style="--c:2;--ct:2;--cm:1;gap:18px">${[['video', 'همه دیده می‌شوند', 'ویدیو و صدای هم‌زمان تا ۱۰ نفر؛ استاد هر کسی را که کم صحبت کرده می‌بیند.'], ['board', 'وایت‌برد مشترک', 'استاد می‌نویسد، شما همان لحظه تمرین می‌کنید.'], ['audio', 'شنیداری هم‌زمان', 'فایل صوتی برای همه با هم پخش و متوقف می‌شود.'], ['split', 'گروه‌های کوچک', 'تمرین دو یا سه‌نفره با زمان‌سنج و برگهٔ تمرین.'], ['words', 'واژه‌های جلسه', 'واژه‌هایی که استاد سنجاق می‌کند در فلش‌کارت‌های شما می‌ماند.'], ['award', 'حضور و گواهی', 'حضور خودکار ثبت می‌شود و پایهٔ گواهی پایان دوره است.']].map(([i, t, s]) => `<div class="row top gap-m"><span class="ico" style="background:rgba(255,255,255,.08);color:var(--teal-l)">${ic(i)}</span><div class="col gap-xs"><b style="color:#fff">${t}</b><span class="sm">${s}</span></div></div>`).join('')}</div>
        <div><a class="btn white" ${go('class-live-student')}>نمایی از کلاس زنده</a></div></div>
      <div class="dt-only">${ph('نمای کلاس زنده روی لپ‌تاپ و گوشی', 'aspect-ratio:4/3.4;border-radius:22px;--ph-a:#13314F;--ph-b:#0E2742;color:#9DB0C2', 'monitor')}</div>
    </div>
  </section>

  <section class="sect" data-wf="Teachers · 4 cards">
    <div class="wrap col gap-l"><div class="row between wrap-r"><h2 class="h1">اساتید ما</h2><a class="lnk" ${go('teachers')}>همهٔ اساتید${ic('arrowL', 's')}</a></div>
    <div class="g" style="--c:4;--ct:2;--cm:1">${D.teachers.slice(0, 4).map(teacherCard).join('')}</div></div>
  </section>

  <section class="sect" style="background:var(--card);border-block:1px solid var(--line)" data-wf="Reviews · approved only, ‘First L.’ names">
    <div class="wrap col gap-l"><div class="row between wrap-r gap-l"><div class="col gap-s"><h2 class="h1">زبان‌آموزان چه می‌گویند</h2><div class="row gap-s">${stars(5)}<b class="num">۴٫۸ از ۵</b><span class="mut sm">· ۳۲۸ نظر تأییدشده</span></div></div><a class="lnk" ${go('about')}>نظرهای بیشتر${ic('arrowL', 's')}</a></div>
    <div class="g" style="--c:3;--ct:2;--cm:1">${review('سارا کریمی', 'کلاس کوچک یعنی هر جلسه حداقل چند بار حرف می‌زنم. گروه‌های دو نفره بهترین بخشش است.', 5, 'B1 · مهر ۱۴۰۵')}${review('آرش محمدی', 'تعیین سطح دقیق بود؛ از A2 شروع کردم و الان B1 هستم. فایل‌های شنیداری کلاس خیلی کمک کرد.', 5, 'A2 · شهریور ۱۴۰۵')}${review('الهام شریفی', 'برنامهٔ کلاس‌ها و تکالیف در پنل مرتب است. گاهی صدا قطع می‌شد ولی سریع وصل شد.', 4, 'آیلتس · مرداد ۱۴۰۵')}</div></div>
  </section>

  <section class="sect" data-wf="This week · upcoming classes with seats left">
    <div class="wrap col gap-l"><div class="row between wrap-r"><h2 class="h1">کلاس‌های این هفته</h2><a class="lnk" ${go('schedule')}>برنامهٔ کامل${ic('arrowL', 's')}</a></div>
    <div class="g" style="--c:4;--ct:2;--cm:1">${[['A1', 'انگلیسی عمومی ۱', 'یکشنبه و سه‌شنبه · ۱۰:۰۰', 'نگار امینی', 4], ['B1', 'انگلیسی عمومی ۳', 'شنبه و دوشنبه · ۱۸:۰۰', 'مریم صالحی', 2], ['B2+', 'آمادگی آیلتس', 'یکشنبه و سه‌شنبه · ۱۹:۰۰', 'علی رضوانی', 1], ['B1', 'کلوپ مکالمه', 'شنبه و چهارشنبه · ۱۶:۰۰', 'سپیده فرهمند', 3]].map(([l, t, w, te, s]) => `<a class="card s hov col gap-s" ${go('course')}><div class="row between">${lvl(l)}${pill(`${fa(s)} جای خالی`, s < 2 ? 'warn' : 'teal')}</div><b>${t}</b><span class="sm mut row gap-xs">${ic('clock', 's')}<span class="num">${faT(w)}</span></span><span class="sm mut row gap-xs">${ic('user', 's')}${te}</span>${bar(((10 - s) / 10) * 100, s < 2 ? 'warn' : '')}</a>`).join('')}</div></div>
  </section>

  <section class="sect s" data-wf="Grammar articles · SEO + trust">
    <div class="wrap col gap-l"><div class="row between wrap-r"><h2 class="h2">از درس‌های گرامر</h2><a class="lnk" ${go('grammar')}>همهٔ درس‌ها${ic('arrowL', 's')}</a></div>
    <div class="g" style="--c:3;--ct:3;--cm:1">${[['Present perfect continuous', 'حال کامل استمراری', 'B1'], ['Conditionals 0–3', 'جمله‌های شرطی', 'B1'], ['Articles: a, an, the', 'حروف تعریف', 'A1']].map(([e, f, l]) => `<a class="card s hov col gap-xs" ${go('grammar-article')}><div class="row between">${lvl(l)}<span class="xs mut">۸ دقیقه مطالعه</span></div><b class="lat ltr" style="font-size:17px">${e}</b><span class="sm mut">${f}</span></a>`).join('')}</div></div>
  </section>

  <section class="sect s" style="background:var(--card);border-block:1px solid var(--line)" data-wf="FAQ preview · first five published questions"><div class="wrap split rev t-stack" style="--aside:340px">
    <div class="col gap-m"><span class="eyebrow">پیش از ثبت‌نام</span><h2 class="h1">پرسش‌های پرتکرار</h2><p class="mut">اگر پاسخ‌تان اینجا نیست، پیام بگذارید تا با شما تماس بگیریم.</p><div class="row wrap-r gap-s"><a class="btn sec" ${go('faq')}>همهٔ پرسش‌ها</a><a class="btn ghost" ${go('contact')}>تماس با ما${ic('arrowL', 's')}</a></div></div>
    <div class="faq">${D.faqs.filter(f => f[2]).slice(0, 5).map(([q, a], i) => `<details${i === 0 ? ' open' : ''}><summary>${q}<span class="pm">${ic('plus', 's')}</span></summary><p class="ans">${a}</p></details>`).join('')}</div>
  </div></section>

  <section class="sect s"><div class="wrap"><div class="card navy row between wrap-r gap-l" style="padding:36px 40px" data-wf="Closing CTA">
    <div class="col gap-s"><h2 class="h1">هنوز سطح‌تان را نمی‌دانید؟</h2><p style="max-width:52ch">فرم ۲ دقیقه‌ای را پر کنید؛ برای آزمون شفاهی و کتبی ۲۰ دقیقه‌ای با شما تماس می‌گیریم. رایگان است.</p></div>
    <div class="row wrap-r gap-s"><a class="btn pri lg" ${go('placement')}>درخواست تعیین سطح</a><a class="btn onnavy lg" ${go('schedule')}>برنامهٔ کلاس‌ها</a></div></div></div></section>
`, { bar: true, mcta: `<a class="btn pri block" ${go('placement')}>تعیین سطح رایگان</a><a class="btn sec" ${go('courses')}>دوره‌ها</a>` }));

/* ---------- courses ---------- */
page('courses', {
  g: 'Public site', en: 'Courses', fa: 'دوره‌ها', path: '/courses', role: 'public',
  n: { goal: 'Help a visitor find the right course for their level and schedule.', pts: ['Desktop: filter column + 3-column results. Tablet: filters become a chip row. Mobile: one “Filters (2)” button opens a bottom sheet.', 'Cards show level, open classes, sessions, length, capacity, teacher and fee, so most decisions happen without opening a detail page.', 'A placement card sits inside the results for people who do not know their level.'], add: ['Language filter (teacher profiles already store languages × levels).'] }
}, () => {
  const lang = ui('lang', 'all'), lv = ui('lv', 'all');
  const list = D.courses.filter(c => (lang === 'all' || c.lang === lang) && (lv === 'all' || c.l.startsWith(lv)));
  const filters = `<div class="col gap-l">
    <div class="col gap-s"><b class="sm">زبان</b>${chips([['all', 'همه', 8], ['انگلیسی', 'انگلیسی', 7], ['آلمانی', 'آلمانی', 1]], lang, 'lang')}</div>
    <div class="col gap-s"><b class="sm">سطح</b>${chips([['all', 'همه'], ['Pre', 'Pre-A1'], ['A', 'A1–A2'], ['B', 'B1–B2'], ['C', 'C1–C2']], lv, 'lv')}</div>
    <div class="col gap-s"><b class="sm">نوع کلاس</b>${chips([['g', 'گروهی آنلاین'], ['s', 'نیمه‌خصوصی'], ['p', 'خصوصی']], 'g')}</div>
    <label class="row between sm m6" style="cursor:pointer">فقط کلاس‌های در حال ثبت‌نام ${sw(true, 'فقط کلاس‌های در حال ثبت‌نام')}</label>
  </div>`;
  const sheet = ui('fs') === '1' ? `<div class="ov"><div class="scrim" ${setA('fs=')}></div><div class="sheet"><div class="row between" style="margin-bottom:14px"><b class="h3">فیلترها</b><button type="button" class="btn ghost sm" ${setA('lang=all;lv=all')}>پاک کردن</button></div>${filters}<button type="button" class="btn pri lg block" style="margin-top:20px" ${setA('fs=')}>نمایش ${fa(list.length)} دوره</button></div></div>` : '';
  const cards = list.map(courseCard);
  cards.splice(Math.min(3, cards.length), 0, `<div class="card navy col gap-m" style="justify-content:center"><span class="ico" style="background:rgba(255,255,255,.08);color:var(--teal-l)">${ic('target')}</span><h3 class="h2">سطح‌تان را نمی‌دانید؟</h3><p class="sm">تعیین سطح رایگان است و کمتر از ۲۰ دقیقه طول می‌کشد.</p><a class="btn pri" ${go('placement')}>درخواست تعیین سطح</a></div>`);
  return pub('courses', `
    <section class="phead" data-wf="Page header · title, intro, search"><div class="wrap col gap-m">${crumbs([['خانه', 'home'], ['دوره‌ها']])}<div class="row between wrap-r gap-l" style="align-items:flex-end"><div class="col gap-s"><h1 class="h1">دوره‌های آموزشی</h1><p class="lead">دوره‌های فعال ترم پاییز ۱۴۰۵. سطح، ساعت و استاد را مقایسه کنید.</p></div>${search('جستجوی دوره، مثلاً آیلتس', 'dt-only')}</div></div></section>
    <section class="sect s"><div class="wrap split rev" style="--aside:268px">
      <aside class="card col gap-l d-only sticky" data-wf="Filters (desktop column)"><b class="h3">فیلترها</b>${filters}</aside>
      <div class="col gap-l">
        <div class="t-only" data-wf="Filters (tablet chip row)">${chips([['all', 'همهٔ زبان‌ها'], ['انگلیسی', 'انگلیسی'], ['آلمانی', 'آلمانی']], lang, 'lang', 'scroll')}<div style="height:8px"></div>${chips([['all', 'همهٔ سطح‌ها'], ['A', 'A1–A2'], ['B', 'B1–B2'], ['C', 'C1–C2'], ['Pre', 'کودکان']], lv, 'lv', 'scroll')}</div>
        <div class="row between gap-s"><span class="sm mut"><b class="num" style="color:var(--ink)">${fa(list.length)}</b> دوره</span><span class="row gap-s"><button type="button" class="btn sec sm m-only" ${setA('fs=1')}>${ic('filter', 's')}فیلترها${lang !== 'all' || lv !== 'all' ? ' (۱)' : ''}</button><label class="inpw"><span class="sr">مرتب‌سازی</span><select class="inp" style="height:36px;font-size:13.5px;width:auto">${['پیشنهادی', 'نزدیک‌ترین شروع', 'کمترین شهریه', 'سطح'].map(x => `<option>${x}</option>`).join('')}</select></label></span></div>
        <div class="g" style="--c:3;--ct:2;--cm:1" data-wf="Results grid">${cards.join('')}</div>
      </div>
    </div></section>`, { over: sheet });
});

/* ---------- course detail ---------- */
page('course', {
  g: 'Public site', en: 'Course detail', fa: 'جزئیات دوره', path: '/courses/[id]', role: 'public',
  n: { goal: 'Answer “is this my course, when, with whom, how much” and send the visitor to enrollment.', pts: ['Enrollment card is sticky on desktop and tablet; on phones it becomes a sticky bottom bar with fee and CTA.', 'Open classes are radio cards with teacher, days, time and a seats-left bar.', 'Syllabus is an accordion by unit so long programmes stay scannable.'], add: ['CTA sends a placement request pre-filled with the chosen class (staff still enrolls, as today).'] }
}, () => {
  const c = course('ge-b1'); const pick = ui('cls', 'a'); const open = ui('u', '1');
  const classes = [['a', 'B1-پاییز-۰۲', 'مریم صالحی', 'شنبه و دوشنبه · ۱۸:۰۰ تا ۱۹:۳۰', 2], ['b', 'B1-پاییز-۰۴', 'سپیده فرهمند', 'یکشنبه و سه‌شنبه · ۱۰:۰۰ تا ۱۱:۳۰', 6]];
  const units = [['Life stories', 'گذشتهٔ ساده و حال کامل؛ تعریف کردن تجربه‌ها'], ['Plans & predictions', 'will و going to؛ صحبت دربارهٔ آینده'], ['Travel', 'فعل‌های وجهی الزام؛ موقعیت‌های سفر'], ['Work & study', 'حال کامل استمراری؛ مصاحبه و رزومهٔ کوتاه'], ['Stories', 'زمان‌های روایی؛ داستان‌گویی'], ['Opinions', 'مقایسه و بیان نظر؛ بحث گروهی']];
  const enroll = `<div class="card raise col gap-m" data-wf="Enrollment card · sticky">
    <div class="row between"><span class="price num" style="font-size:22px">${rial(c.fee)}</span><span class="xs mut">کل دوره · ${fa(24)} جلسه</span></div>
    <div class="col gap-s"><b class="sm">کلاس‌های در حال ثبت‌نام</b>${classes.map(([k, code, t, w, s]) => `<button type="button" class="opt-c${on(pick === k)}" ${setA('cls=' + k)} style="align-items:flex-start"><span class="rad" style="margin-top:3px"></span><span class="col gap-xs grow" style="gap:2px"><b class="sm">${code} · ${t}</b><span class="xs mut num">${faT(w)}</span><span class="row gap-s xs" style="margin-top:6px">${bar((10 - s) * 10, s < 3 ? 'warn' : '')}<span class="${s < 3 ? '' : 'mut'}" style="white-space:nowrap;color:${s < 3 ? 'var(--warn)' : ''}">${fa(s)} جای خالی</span></span></span></button>`).join('')}</div>
    <a class="btn pri lg block" ${go('placement')}>درخواست ثبت‌نام در این کلاس</a>
    <p class="xs mut" style="text-align:center">بعد از درخواست، پذیرش برای تأیید سطح و صدور فاکتور تماس می‌گیرد.</p>
  </div>`;
  return pub('courses', `
    <section class="phead" data-wf="Course header · level, title, facts"><div class="wrap col gap-m">${crumbs([['خانه', 'home'], ['دوره‌ها', 'courses'], [c.fa]])}
      <div class="row top gap-l wrap-r"><div class="col gap-m grow"><div class="row gap-s">${lvl(c.l, 'l')}${pill('آنلاین زنده', 'teal')}${pill(`${fa(2)} کلاس در حال ثبت‌نام`, 'ok', true)}</div><h1 class="h-xl" style="font-size:clamp(28px,3.4cqw,42px)">${c.fa}</h1><p class="lat ltr mut" style="font-size:18px;font-style:italic;text-align:right">${c.en}</p>
      <p class="lead">برای کسانی که می‌توانند گفت‌وگوی روزمرهٔ ساده داشته باشند و می‌خواهند در سفر، کار و موقعیت‌های واقعی روان‌تر حرف بزنند.</p>
      <div class="row wrap-r gap-l sm"><span class="row gap-xs">${ic('cal', 's')}${fa(24)} جلسه</span><span class="row gap-xs">${ic('clock', 's')}${fa(90)} دقیقه</span><span class="row gap-xs">${ic('users', 's')}حداکثر ${fa(10)} نفر</span><span class="row gap-xs">${stars(5)}<b class="num">۴٫۹</b><span class="mut">(۶۴)</span></span></div></div></div>
    </div></section>
    <section class="sect s"><div class="wrap split" style="--aside:380px;--aside-t:320px">
      <div class="col gap-xl">
        <div class="col gap-m" data-wf="About"><h2 class="h2">دربارهٔ دوره</h2><div class="prose"><p>در این دوره بیشتر وقت کلاس صرف صحبت کردن می‌شود. هر جلسه با گرم‌کردن کوتاه شروع می‌شود، استاد ساختار یا واژگان تازه را روی وایت‌برد توضیح می‌دهد و بعد در گروه‌های دو یا سه‌نفره تمرین می‌کنید.</p><p>فایل‌های شنیداری کتاب همزمان برای همه پخش می‌شود و واژه‌های هر جلسه در پنل شما می‌ماند تا قبل از جلسهٔ بعد مرور کنید.</p></div></div>
        <div class="col gap-m" data-wf="Highlights"><h2 class="h2">در پایان دوره می‌توانید</h2><div class="g" style="--c:2;--ct:1;--cm:1;gap:12px">${['تجربه‌ها و برنامه‌هایتان را با جزئیات تعریف کنید', 'در فرودگاه، هتل و رستوران بدون نگرانی صحبت کنید', 'ایمیل‌ها و پیام‌های کاری کوتاه بنویسید', 'نظرتان را در بحث گروهی بگویید و از آن دفاع کنید'].map(t => `<div class="row top gap-s"><span class="ico" style="width:28px;height:28px;border-radius:8px">${ic('check', 's')}</span><span>${t}</span></div>`).join('')}</div></div>
        <div class="col gap-m" data-wf="Syllabus · accordion by unit"><div class="row between"><h2 class="h2">سرفصل‌ها</h2><span class="sm mut">۶ واحد · هر واحد ۴ جلسه</span></div><div class="acc card" style="padding-block:4px">${units.map(([e, f], i) => `<div><button type="button" class="acc-h" ${setA('u=' + (open === String(i + 1) ? '0' : i + 1))} aria-expanded="${open === String(i + 1)}"><span class="lat" style="color:var(--faint);font-size:15px">${String(i + 1).padStart(2, '0')}</span><span class="col gap-xs grow" style="gap:0"><span class="lat ltr" style="text-align:right">${e}</span><span class="sm mut" style="font-weight:400">${f}</span></span>${ic(open === String(i + 1) ? 'chevU' : 'chevD', 's')}</button>${open === String(i + 1) ? `<div class="acc-b"><ul class="col gap-xs">${['جلسهٔ ۱: واژگان و شنیداری', 'جلسهٔ ۲: ساختار گرامری روی وایت‌برد', 'جلسهٔ ۳: تمرین در گروه‌های کوچک', 'جلسهٔ ۴: مرور، آزمونک و تکلیف نوشتاری'].map(x => `<li class="row gap-s">${ic('checkC', 's')}${x}</li>`).join('')}</ul></div>` : ''}</div>`).join('')}</div></div>
        <div class="col gap-m" data-wf="Teachers of this course"><h2 class="h2">اساتید این دوره</h2><div class="g" style="--c:2;--ct:1;--cm:1">${[0, 4].map(i => { const t = D.teachers[i]; return `<a class="card s hov row gap-m" ${go('teacher')}>${av(t.n, 'l')}<span class="col gap-xs grow" style="gap:0"><b>${t.n}</b><span class="sm mut">${t.tag}</span><span class="row gap-xs xs">${ic('star', 's fill')}${fa(t.r)} · ${fa(t.y)} سال سابقه</span></span>${ic('chevL', 's')}</a>`; }).join('')}</div></div>
        <div class="col gap-m" data-wf="Reviews"><h2 class="h2">نظر زبان‌آموزان این دوره</h2><div class="g" style="--c:2;--ct:1;--cm:1">${review('مهسا رضایی', 'گروه‌های دو نفره باعث شد خجالتم بریزد. تکالیف نوشتاری با بازخورد دقیق برمی‌گشت.', 5, 'مهر ۱۴۰۵')}${review('کیان صادقی', 'ساعت عصر برای من که کار می‌کنم عالی بود. کاش جلسات جبرانی بیشتری بود.', 4, 'شهریور ۱۴۰۵')}</div></div>
      </div>
      <aside class="sticky dt-only">${enroll}</aside>
    </div><div class="wrap m-only" style="margin-top:20px">${enroll}</div></section>`,
    { mcta: `<span class="col gap-xs grow" style="gap:0"><span class="xs mut">شهریهٔ کل دوره</span><span class="price num">${rial(c.fee)}</span></span><a class="btn pri" ${go('placement')}>درخواست ثبت‌نام</a>` });
});

/* ---------- teachers ---------- */
page('teachers', {
  g: 'Public site', en: 'Teachers', fa: 'اساتید', path: '/teachers', role: 'public',
  n: { goal: 'Let learners pick a teacher by language, level and class type.', pts: ['Cards lead with photo, rating and specialty; language × level and teaching modes follow as chips.', '3 columns on desktop, 2 on tablet, 1 on phones; filters scroll horizontally on small screens.'], add: [] }
}, () => pub('teachers', `
  <section class="phead"><div class="wrap col gap-m">${crumbs([['خانه', 'home'], ['اساتید']])}<div class="col gap-s"><h1 class="h1">اساتید</h1><p class="lead">با اساتید مؤسسه، زبان‌ها، سطح‌ها و شیوه‌های تدریس آن‌ها آشنا شوید.</p></div>
  <div class="col gap-s" data-wf="Filters · language, level, mode">${chips([['all', 'همهٔ زبان‌ها'], ['en', 'انگلیسی'], ['de', 'آلمانی']], ui('tl', 'all'), 'tl', 'scroll')}${chips([['all', 'همهٔ شیوه‌ها'], ['on', 'آنلاین'], ['g', 'گروهی'], ['s', 'نیمه‌خصوصی'], ['p', 'خصوصی']], ui('tm', 'all'), 'tm', 'scroll')}</div></div></section>
  <section class="sect s"><div class="wrap"><div class="g" style="--c:3;--ct:2;--cm:1" data-wf="Teacher cards">${D.teachers.map(teacherCard).join('')}</div></div></section>`));

/* ---------- teacher profile ---------- */
page('teacher', {
  g: 'Public site', en: 'Teacher profile', fa: 'پروفایل استاد', path: '/teachers/[id]', role: 'public',
  n: { goal: 'Build trust in one teacher and route to their open classes or a private-class request.', pts: ['Languages × CEFR levels shown as a matrix instead of a comma list.', 'Reviews show the rating distribution; the review form explains who can post (students of this teacher) instead of failing silently.', 'On phones the intro video moves under the name block and open classes come before the bio.'], add: ['Intro video slot (optional upload in teacher profile editor).'] }
}, () => {
  const t = D.teachers[0];
  const lv = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'];
  return pub('teachers', `
  <section class="phead" data-wf="Profile header"><div class="wrap col gap-l">${crumbs([['خانه', 'home'], ['اساتید', 'teachers'], [t.n]])}
    <div class="row gap-l wrap-r">${ph('', 'width:112px;height:112px;border-radius:50%;flex:none', 'user')}<div class="col gap-s grow"><h1 class="h1">${t.n}</h1><p class="lead" style="font-size:16px">${t.tag} · ${fa(t.y)} سال سابقهٔ تدریس</p><div class="row wrap-r gap-s">${stars(5)}<b class="num">${fa(t.r)}</b><span class="sm mut">از ${fa(t.rc)} نظر</span><span class="vline dt-only"></span>${t.modes.map(m => pill(m, 'navy')).join('')}</div></div>
    <div class="row wrap-r gap-s m-col"><a class="btn pri" ${go('course')}>کلاس‌های باز این استاد</a><a class="btn sec" ${go('placement')}>درخواست کلاس خصوصی</a></div></div></div></section>
  <section class="sect s"><div class="wrap split" style="--aside:360px;--aside-t:300px">
    <div class="col gap-xl">
      ${ph('ویدیوی معرفی (۱ دقیقه)', 'aspect-ratio:16/9;border-radius:18px', 'play')}
      <div class="col gap-m" data-wf="Bio"><h2 class="h2">دربارهٔ استاد</h2><div class="prose"><p>کارشناسی ارشد آموزش زبان انگلیسی (TEFL) و گواهی CELTA. بیشتر با زبان‌آموزان بزرگسال سطح A2 تا B2 کار می‌کنم و تمرکزم روی روان صحبت کردن در موقعیت‌های واقعی است.</p></div></div>
      <div class="col gap-m" data-wf="Teaching style"><h2 class="h2">روش تدریس</h2><div class="g" style="--c:3;--ct:3;--cm:1;gap:12px">${[['chat', 'بیشترِ کلاس صحبت', 'سهم صحبت زبان‌آموز بالای ۶۰٪'], ['split', 'کار گروهی', 'تمرین دو یا سه‌نفره در هر جلسه'], ['edit', 'بازخورد نوشتاری', 'روبریک محتوا، سازمان‌دهی، زبان']].map(([i, a, b]) => `<div class="card s col gap-xs"><span class="ico">${ic(i)}</span><b class="sm">${a}</b><span class="xs mut">${b}</span></div>`).join('')}</div></div>
      <div class="col gap-m" data-wf="Languages × CEFR matrix"><h2 class="h2">زبان‌ها و سطح‌ها</h2>${tbl(['زبان', ...lv], [[`<b>انگلیسی</b>`, ...lv.map((l, i) => i < 5 ? `<span class="tl">${ic('check', 's')}</span>` : '<span class="faint">—</span>')]], { scroll: 520 })}</div>
      <div class="col gap-m" data-wf="Reviews · distribution + list + who can post"><h2 class="h2">نظرات زبان‌آموزان</h2>
        <div class="card row gap-xl wrap-r"><div class="col gap-xs" style="align-items:center"><span class="h-xl num" style="font-size:48px">${fa(t.r)}</span>${stars(5)}<span class="xs mut">${fa(t.rc)} نظر</span></div><div class="col gap-s grow" style="min-width:220px">${[[5, 78], [4, 16], [3, 4], [2, 1], [1, 1]].map(([s, v]) => `<div class="row gap-s xs"><span class="num" style="width:12px">${fa(s)}</span>${ic('star', 's fill')}<div class="grow">${bar(v)}</div><span class="num mut" style="width:34px">${pct(v)}</span></div>`).join('')}</div></div>
        <div class="g" style="--c:2;--ct:1;--cm:1">${review('ترانه موسوی', 'صبور و دقیق. هر جلسه یاد می‌گیرم چطور جمله‌ام را طبیعی‌تر بگویم.', 5, 'B1 · مهر ۱۴۰۵')}${review('پارسا نوری', 'تمرین‌های گروهی خیلی خوب طراحی شده‌اند و وقت کلاس هدر نمی‌رود.', 5, 'A2 · تیر ۱۴۰۵')}</div>
        <div class="note navy">${ic('info')}<div class="col gap-xs"><b>ثبت نظر</b><span class="sm">فقط زبان‌آموزانی که با این استاد کلاس داشته‌اند می‌توانند نظر بدهند. نظر بعد از تأیید پذیرش نمایش داده می‌شود.</span><a class="lnk sm" ${go('login')}>ورود برای ثبت نظر</a></div></div>
      </div>
    </div>
    <aside class="col gap-m sticky" data-wf="Open classes of this teacher">
      <div class="card col gap-m"><b class="h3">کلاس‌های باز</b>${[['B1', 'انگلیسی عمومی ۳', 'شنبه و دوشنبه · ۱۸:۰۰', 2], ['A1', 'انگلیسی عمومی ۱', 'یکشنبه و سه‌شنبه · ۱۷:۰۰', 5]].map(([l, n, w, s]) => `<a class="row top gap-m" ${go('course')} style="padding:12px;border-radius:12px;background:var(--paper)">${lvl(l)}<span class="col gap-xs grow" style="gap:2px"><b class="sm">${n}</b><span class="xs mut num">${faT(w)}</span></span>${pill(`${fa(s)} جا`, s < 3 ? 'warn' : 'teal')}</a>`).join('')}<a class="btn sec block" ${go('schedule')}>برنامهٔ کامل</a></div>
      <div class="card col gap-s"><b class="h4">اطلاعات</b><dl class="kv"><dt>زبان</dt><dd>انگلیسی</dd><dt>سطح‌ها</dt><dd class="ltr" style="text-align:left">${t.lv}</dd><dt>سابقه</dt><dd>${fa(t.y)} سال</dd><dt>کلاس خصوصی</dt><dd>دارد</dd></dl></div>
    </aside>
  </div></section>`);
});

/* ---------- placement request (3 steps) ---------- */
page('placement', {
  g: 'Public site', en: 'Placement request', fa: 'درخواست تعیین سطح', path: '/placement-request', role: 'public',
  n: { goal: 'Collect a placement request with the least effort and no dead ends.', pts: ['Same fields as today, split into three short steps with a progress bar; each step fits one phone screen.', 'Current level offers “I don’t know” first, with can-do hints, so nobody guesses.', '“What happens next” stays visible beside the form (below it on phones).', 'Success state repeats the phone number we will call and offers next steps.'], add: ['Step UI is front-end only; the POST /api/PlacementRequests payload is unchanged.'] }
}, () => {
  const s = +ui('st', '1'); const done = ui('done') === '1';
  const steps = `<div class="steps" aria-label="مراحل">${[['۱', 'مشخصات'], ['۲', 'زبان و سطح'], ['۳', 'نوع کلاس']].map(([n, t], i) => `${i ? `<span class="ln${s > i ? ' done' : ''}"></span>` : ''}<span class="st${s === i + 1 ? ' on' : s > i + 1 ? ' done' : ''}"><b>${s > i + 1 ? ic('check', 's') : n}</b><span>${t}</span></span>`).join('')}</div>`;
  const body = s === 1 ? `<div class="fgrid">${fld('نام', inp('', 'نیما'))}${fld('نام خانوادگی', inp('', 'احمدی'))}${fld('شماره موبایل', inp('۰۹۱۲۱۲۳۴۵۶۷', '۰۹۱۲۴۵۶۷۸۹۰', 'tel', 'ltr'), 'با همین شماره برای هماهنگی تماس می‌گیریم.')}${fld('سن', inp('مثلاً ۲۵', '۲۸', 'text'))}<div class="full">${fld('ایمیل', inp('name@example.com', '', 'email', 'ltr'), '', true)}</div></div>`
    : s === 2 ? `<div class="col gap-l"><div class="col gap-s"><span class="lbl">زبان مورد نظر</span><div class="opts">${[['en', 'انگلیسی', '۷ دوره'], ['de', 'آلمانی', '۱ دوره']].map(([k, t, x]) => `<button type="button" class="opt-c${on(ui('pl', 'en') === k)}" ${setA('pl=' + k)}><span class="rad"></span><span class="grow">${t}</span><span class="xs mut">${x}</span></button>`).join('')}</div></div>
      <div class="col gap-s"><span class="lbl">سطح فعلی <span class="opt">(اختیاری)</span></span>${chips([['?', 'نمی‌دانم'], ['A1', 'A1'], ['A2', 'A2'], ['B1', 'B1'], ['B2', 'B2'], ['C1', 'C1'], ['C2', 'C2']], ui('plv', '?'), 'plv')}<p class="hint">${ui('plv', '?') === '?' ? 'اشکالی ندارد؛ آزمون تعیین سطح دقیقاً برای همین است.' : (CANDO.find(c => c[0] === ui('plv'))?.[2] || '')}</p></div></div>`
      : `<div class="col gap-l"><div class="col gap-s"><span class="lbl">نوع کلاس مورد نظر</span><div class="opts">${[['g', 'گروهی آنلاین', 'تا ۱۰ نفر'], ['s', 'نیمه‌خصوصی', '۲ تا ۴ نفر'], ['p', 'خصوصی', 'یک‌به‌یک'], ['a', 'فرقی ندارد', '']].map(([k, t, x]) => `<button type="button" class="opt-c${on(ui('pm', 'g') === k)}" ${setA('pm=' + k)}><span class="rad"></span><span class="grow">${t}</span><span class="xs mut">${x}</span></button>`).join('')}</div></div>
      <div class="col gap-s"><span class="lbl">زمان مناسب <span class="opt">(اختیاری)</span></span>${chips([['m', 'صبح'], ['n', 'ظهر'], ['e', 'عصر'], ['x', 'شب']], ui('pt', 'e'), 'pt')}</div>
      ${fld('توضیحات', area('مثلاً برای مهاجرت کاری به آیلتس نیاز دارم', '', 3), '', true)}</div>`;
  const next = `<div class="row between gap-s" style="margin-top:8px">${s > 1 ? `<button type="button" class="btn sec" ${setA('st=' + (s - 1))}>${ic('arrowR')}قبلی</button>` : '<span></span>'}${s < 3 ? `<button type="button" class="btn pri" ${setA('st=' + (s + 1))}>بعدی${ic('arrowL')}</button>` : `<button type="button" class="btn pri" ${setA('done=1')}>ثبت درخواست</button>`}</div>`;
  const success = `<div class="col gap-l" style="align-items:center;text-align:center;padding-block:20px"><span class="ico l ok" style="width:72px;height:72px;border-radius:50%">${ic('check', 'xl')}</span><h2 class="h1">درخواست شما ثبت شد</h2><p class="lead" style="text-align:center">همکاران ما تا پایان یک روز کاری با شمارهٔ <b class="num ltr">۰۹۱۲۴۵۶۷۸۹۰</b> تماس می‌گیرند تا زمان آزمون را هماهنگ کنند.</p><div class="well col gap-xs" style="width:100%;max-width:420px;text-align:start"><dl class="kv"><dt>زبان</dt><dd>انگلیسی</dd><dt>سطح فعلی</dt><dd>نمی‌دانم</dd><dt>نوع کلاس</dt><dd>گروهی آنلاین · عصر</dd></dl></div><div class="row wrap-r gap-s" style="justify-content:center"><a class="btn pri" ${go('courses')}>دیدن دوره‌ها</a><button type="button" class="btn sec" ${setA('done=;st=1')}>ثبت درخواست دیگر</button></div></div>`;
  return pub('placement', `
  <section class="phead"><div class="wrap col gap-s">${crumbs([['خانه', 'home'], ['تعیین سطح']])}<h1 class="h1">درخواست تعیین سطح رایگان</h1><p class="lead">سه مرحلهٔ کوتاه؛ کمتر از دو دقیقه.</p></div></section>
  <section class="sect s"><div class="wrap split" style="--aside:340px;--aside-t:280px">
    <form class="card raise col gap-l" data-wf="3-step form · progress, one step per screen on phones">${done ? success : `${steps}<div class="hr"></div>${body}${next}`}</form>
    <aside class="col gap-m" data-wf="What happens next">
      <div class="card flat col gap-m"><b class="h3">بعد از ثبت درخواست</b>${[['phone', 'تماس همکاران ما', 'تا یک روز کاری'], ['quiz', 'آزمون ۲۰ دقیقه‌ای', 'شفاهی و کتبی، آنلاین'], ['users', 'پیشنهاد کلاس', 'هم‌سطح، با ساعت مناسب شما']].map(([i, t, x], k) => `<div class="row top gap-m"><span class="ico" style="background:var(--card)">${ic(i)}</span><div class="col gap-xs" style="gap:0"><b class="sm">${fa(k + 1)}. ${t}</b><span class="xs mut">${x}</span></div></div>`).join('')}</div>
      <div class="note navy">${ic('shield')}<span class="sm">شماره و اطلاعات شما فقط برای هماهنگی تعیین سطح استفاده می‌شود.</span></div>
    </aside>
  </div></section>`);
});

/* ---------- about ---------- */
page('about', {
  g: 'Public site', en: 'About us', fa: 'دربارهٔ ما', path: '/about', role: 'public',
  n: { goal: 'Explain who the institute is and why its classes work, then hand off to placement.', pts: ['Mission and photo first; the four reasons from the current copy become a scannable grid.', 'Lesson rhythm is a real sequence that matches the classroom agenda bar.', 'Contact details stay as placeholders until the institute supplies them.'], add: [] }
}, () => pub('about', `
  <section class="phead"><div class="wrap col gap-s">${crumbs([['خانه', 'home'], ['دربارهٔ ما']])}<h1 class="h1">دربارهٔ ما</h1><p class="lead">آشنایی با مؤسسه، مأموریت و شیوهٔ کار ما</p></div></section>
  <section class="sect s"><div class="wrap split t-stack" style="--aside:520px" data-wf="Mission + photo">
    <div class="col gap-m"><span class="eyebrow">مأموریت ما</span><h2 class="h1">آموزش زبان در کلاس‌های کوچک، با استادان باتجربه</h2><div class="prose"><p>ما کلاس‌ها را کوچک نگه می‌داریم تا هر زبان‌آموز در هر جلسه فرصت صحبت کردن داشته باشد. کلاس‌ها آنلاین و زنده‌اند و ترکیبی از کار با کل کلاس و تمرین در گروه‌های کوچک دارند.</p><p>[متن معرفی مؤسسه: سال تأسیس، مجوزها و تیم آموزشی]</p></div></div>
    ${ph('عکس کلاس یا تیم آموزشی', 'aspect-ratio:4/3;border-radius:22px', 'image')}
  </div></section>
  <section class="sect s" style="background:var(--card);border-block:1px solid var(--line)"><div class="wrap col gap-l"><h2 class="h1">چرا tobe؟</h2>
  <div class="g" style="--c:4;--ct:2;--cm:1" data-wf="Why us · 4 reasons">${[['users', 'کلاس‌های کم‌جمعیت', 'حداکثر ۱۰ نفر در هر کلاس'], ['target', 'تعیین سطح رایگان', 'پیش از ثبت‌نام، با آزمون کوتاه'], ['video', 'کلاس آنلاین زنده', 'ویدیو، گفت‌وگو و وایت‌برد'], ['shield', 'گواهی قابل استعلام', 'با کد سریال، برای هر کسی']].map(([i, t, s]) => `<div class="card col gap-s"><span class="ico">${ic(i)}</span><b class="h3">${t}</b><span class="sm mut">${s}</span></div>`).join('')}</div></div></section>
  <section class="sect s"><div class="wrap col gap-l" data-wf="Lesson rhythm · matches classroom agenda"><h2 class="h1">هر جلسه چطور پیش می‌رود</h2>
  <div class="g" style="--c:5;--ct:3;--cm:1;gap:12px">${[['گرم‌کردن', '۱۰ دقیقه', 'گفت‌وگوی کوتاه دربارهٔ هفته'], ['ورودی تازه', '۲۰ دقیقه', 'واژگان یا ساختار روی وایت‌برد'], ['تمرین', '۲۵ دقیقه', 'شنیداری هم‌زمان و تمرین کلاسی'], ['گروه‌های کوچک', '۲۰ دقیقه', 'کار دو یا سه‌نفره با زمان‌سنج'], ['جمع‌بندی', '۱۵ دقیقه', 'بازخورد، واژه‌ها و تکلیف']].map(([t, m, s], i) => `<div class="card s col gap-xs"><span class="lat" style="font-size:26px;font-weight:600;color:var(--teal-7)">${i + 1}</span><b>${t}</b><span class="xs tl m6">${m}</span><span class="sm mut">${s}</span></div>`).join('')}</div></div></section>
  <section class="sect s" style="background:var(--card);border-block:1px solid var(--line)"><div class="wrap col gap-l"><div class="row between wrap-r gap-m"><h2 class="h1">نظر زبان‌آموزان دربارهٔ مؤسسه</h2><div class="row gap-s">${stars(5)}<b class="num">۴٫۸</b><span class="sm mut">(۳۲۸)</span></div></div><div class="g" style="--c:3;--ct:2;--cm:1">${review('یاسمن قاسمی', 'پذیرش خیلی سریع جواب می‌دهد و فاکتور و پرداخت شفاف است.', 5, 'مهر ۱۴۰۵')}${review('امیر حسینی', 'کلاس آنلاین روی گوشی هم خوب کار می‌کند؛ در مترو هم وصل شدم.', 4, 'شهریور ۱۴۰۵')}${review('بردیا اکبری', 'گواهی را برای کارفرما فرستادم و با کد استعلام تأییدش کردند.', 5, 'مرداد ۱۴۰۵')}</div></div></section>
  <section class="sect s"><div class="wrap split t-stack" style="--aside:480px" data-wf="Contact · placeholders until supplied">
    <div class="col gap-m"><h2 class="h1">تماس با ما</h2><div class="col gap-m">${[['pin', 'نشانی', '[نشانی مؤسسه]'], ['phone', 'تلفن پذیرش', '[شمارهٔ تماس]'], ['mail', 'ایمیل', '[ایمیل پشتیبانی]'], ['clock', 'ساعت پاسخ‌گویی', '[روزها و ساعت کاری]']].map(([i, t, v]) => `<div class="row gap-m"><span class="ico">${ic(i)}</span><div class="col" style="gap:0"><span class="xs mut">${t}</span><b>${v}</b></div></div>`).join('')}</div><div class="row wrap-r gap-s"><a class="btn pri" ${go('placement')}>درخواست تعیین سطح</a></div></div>
    ${ph('نقشه (لینک به نقشه، نه iframe)', 'aspect-ratio:4/3;border-radius:22px', 'pin')}
  </div></section>`));

/* ---------- FAQ ---------- */
page('faq', {
  g: 'Public site', en: 'FAQ', fa: 'پرسش‌های پرتکرار', path: '/faq', role: 'public',
  n: { goal: 'Answer what people ask before enrolling, then hand off to a contact request or placement.', pts: ['One accordion of published questions in the order staff set; the first one starts open.', 'Native details/summary, so it works without JavaScript and every answer is in the server HTML (FAQPage JSON-LD on this page only).', '“Didn’t find your answer?” sits beside the list on desktop and drops below it on tablet and phone.'], add: ['New page. Questions and their order come from the FAQ admin (/dashboard/faqs); drafts never show here.'] }
}, () => {
  const open = +ui('fq', '0');
  const list = D.faqs.filter(f => f[2]);
  return pub('', `
  <section class="phead"><div class="wrap col gap-s">${crumbs([['خانه', 'home'], ['پرسش‌های پرتکرار']])}<h1 class="h1">پرسش‌های پرتکرار</h1><p class="lead">پاسخ کوتاه پرسش‌هایی که پیش از ثبت‌نام زیاد می‌شنویم.</p></div></section>
  <section class="sect s"><div class="wrap split t-stack" style="--aside:340px">
    <div class="faq" data-wf="Accordion · published questions in staff order">${list.map(([q, a], i) => `<details${i === open ? ' open' : ''}><summary ${setA('fq=' + (i === open ? '-1' : i))}>${q}<span class="pm">${ic('plus', 's')}</span></summary><p class="ans">${a}</p></details>`).join('')}</div>
    <aside class="col gap-m" data-wf="Hand-off · contact form or placement">
      <div class="card flat col gap-m"><span class="ico" style="background:var(--card)">${ic('chat')}</span><b class="h3">پاسخ‌تان را پیدا نکردید؟</b><p class="sm mut">پیام بگذارید تا همکاران ما در ساعت کاری با شما تماس بگیرند.</p><a class="btn pri block" ${go('contact')}>ارسال پیام</a><a class="btn sec block" ${go('placement')}>درخواست تعیین سطح رایگان</a></div>
      <div class="note navy">${ic('phone')}<span class="sm">تلفن پذیرش: <b class="num ltr">[شمارهٔ تماس]</b></span></div>
    </aside>
  </div></section>`, { bar: true });
});

/* ---------- contact ---------- */
page('contact', {
  g: 'Public site', en: 'Contact us', fa: 'تماس با ما', path: '/contact', role: 'public',
  n: { goal: 'Let anyone leave a message or ask for a call back without signing in.', pts: ['Name and mobile are required; email, city, a good time to call and the message are optional and say so.', 'Mobile accepts Persian digits and spaces; it is checked on blur and again on the server.', 'A hidden honeypot field and a per-IP rate limit stop bots without a captcha.', 'Contact details and the FAQ link sit beside the form (below it on phones).', 'Success state confirms the number we will call and offers another message.'], add: ['New page. Messages land in /dashboard/contact-requests, newest first, until staff mark them reviewed.'] }
}, () => {
  const done = ui('done') === '1';
  const form = done ? `<div class="col gap-l" style="align-items:center;text-align:center;padding-block:20px" role="status"><span class="ico l ok" style="width:72px;height:72px;border-radius:50%">${ic('check', 'xl')}</span><h2 class="h1">پیام شما رسید</h2><p class="lead" style="text-align:center">همکاران ما در اولین فرصت با شمارهٔ <b class="num ltr">۰۹۱۲۴۵۶۷۸۹۰</b> تماس می‌گیرند.</p><div class="row wrap-r gap-s" style="justify-content:center"><a class="btn pri" ${go('faq')}>پرسش‌های پرتکرار</a><button type="button" class="btn sec" ${setA('done=')}>ارسال پیام دیگر</button></div></div>`
    : `<div class="fgrid">${fld('نام', inp('', 'نیما'))}${fld('نام خانوادگی', inp('', 'احمدی'))}${fld('شماره موبایل', inp('۰۹۱۲۱۲۳۴۵۶۷', '۰۹۱۲۴۵۶۷۸۹۰', 'tel', 'ltr'), 'برای تماس از همین شماره استفاده می‌کنیم.')}${fld('ایمیل', inp('name@example.com', '', 'email', 'ltr'), '', true)}${fld('شهر یا نشانی', inp('مثلاً تهران', ''), '', true)}${fld('زمان مناسب برای تماس', inp('مثلاً شنبه تا چهارشنبه، ۱۰ تا ۱۳', ''), '', true)}<div class="full">${fld('پیام شما', area('دربارهٔ چه دوره یا موضوعی سؤال دارید؟', 'برای کار به مکالمهٔ انگلیسی نیاز دارم؛ کلاس عصرها دارید؟', 4), 'حداکثر ۲۰۰۰ نویسه', true)}</div></div>
    <div class="row between wrap-r gap-m"><span class="xs mut row gap-xs">${ic('shield', 's')}اطلاعات شما فقط برای پاسخ و هماهنگی استفاده می‌شود.</span><button type="button" class="btn pri lg m-block" ${setA('done=1')}>ارسال پیام</button></div>`;
  return pub('', `
  <section class="phead"><div class="wrap col gap-s">${crumbs([['خانه', 'home'], ['تماس با ما']])}<h1 class="h1">تماس با ما</h1><p class="lead">سؤال، پیشنهاد یا درخواست مشاوره دارید؟ پیام بگذارید تا با شما تماس بگیریم.</p></div></section>
  <section class="sect s"><div class="wrap split" style="--aside:340px;--aside-t:280px">
    <form class="card raise col gap-l" data-wf="Contact form · name + mobile required; hidden honeypot">${form}</form>
    <aside class="col gap-m" data-wf="Contact details + FAQ link">
      <div class="card col gap-m">${[['pin', 'نشانی', '[نشانی مؤسسه]'], ['phone', 'تلفن پذیرش', '[شمارهٔ تماس]'], ['mail', 'ایمیل', '[ایمیل پشتیبانی]'], ['clock', 'ساعت پاسخ‌گویی', '[روزها و ساعت کاری]']].map(([i, t, v]) => `<div class="row gap-m"><span class="ico">${ic(i)}</span><div class="col" style="gap:0"><span class="xs mut">${t}</span><b class="sm">${v}</b></div></div>`).join('')}</div>
      <a class="card flat row gap-m hov" ${go('faq')}><span class="ico" style="background:var(--card)">${ic('faq')}</span><span class="col grow" style="gap:0"><b class="sm">پرسش‌های پرتکرار</b><span class="xs mut">شاید پاسخ‌تان همین‌جا باشد</span></span>${ic('chevL', 's')}</a>
    </aside>
  </div></section>`, { bar: true });
});

/* ---------- grammar list ---------- */
const GRAM = [['Articles: a, an, the', 'حروف تعریف', 'A1', 6], ['Present simple vs continuous', 'حال ساده و استمراری', 'A1', 7], ['Present perfect vs past simple', 'حال کامل و گذشتهٔ ساده', 'A2', 9], ['Present perfect continuous', 'حال کامل استمراری', 'B1', 8], ['Conditionals 0–3', 'جمله‌های شرطی', 'B1', 12], ['Passive voice', 'جملهٔ مجهول', 'B1', 10], ['Relative clauses', 'جمله‌واره‌های موصولی', 'B1', 9], ['Reported speech', 'نقل قول غیرمستقیم', 'B2', 11], ['Modals of deduction', 'فعل‌های وجهی استنتاج', 'B2', 8]];
page('grammar', {
  g: 'Public site', en: 'Grammar lessons', fa: 'درس‌های گرامر', path: '/grammar', role: 'public',
  n: { goal: 'Let anyone find a grammar lesson by level or topic; good for SEO and trust.', pts: ['English term (Literata) with the Persian name below, so both audiences can scan.', 'Level chips filter; read time and PDF availability are visible on every card.'], add: [] }
}, () => {
  const f = ui('gl', 'all');
  const list = GRAM.filter(g => f === 'all' || g[2].startsWith(f));
  return pub('grammar', `
  <section class="phead"><div class="wrap col gap-m">${crumbs([['خانه', 'home'], ['گرامر']])}<div class="row between wrap-r gap-l" style="align-items:flex-end"><div class="col gap-s"><h1 class="h1">درس‌های گرامر</h1><p class="lead">درس‌های کوتاه با مثال، تمرین و نسخهٔ PDF برای دانلود.</p></div>${search('جستجو، مثلاً passive')}</div>${chips([['all', 'همه', GRAM.length], ['A', 'A1–A2', 3], ['B1', 'B1', 4], ['B2', 'B2', 2]], f, 'gl', 'scroll')}</div></section>
  <section class="sect s"><div class="wrap"><div class="g" style="--c:3;--ct:2;--cm:1" data-wf="Lesson cards · level, read time, PDF">${list.map(([e, fa_, l, m]) => `<a class="card hov col gap-m" ${go('grammar-article')}><div class="row between">${lvl(l)}<span class="row gap-s xs mut">${ic('clock', 's')}${fa(m)} دقیقه · ${pill('PDF', 'out')}</span></div><div class="col" style="gap:2px"><b class="lat ltr" style="font-size:19px;text-align:right">${e}</b><span class="sm mut">${fa_}</span></div></a>`).join('')}</div></div></section>`);
});

/* ---------- grammar article ---------- */
page('grammar-article', {
  g: 'Public site', en: 'Grammar lesson', fa: 'درس گرامر', path: '/grammar/[slug]', role: 'public',
  n: { goal: 'Teach one structure clearly and end with practice and a path to a class.', pts: ['Reading column capped near 66 characters; table of contents in a sticky side column on desktop.', 'Formula and examples are set LTR in Literata inside RTL text, with ✓/✗ marks for correct and wrong use.', 'Three-question check gives instant feedback; tap an answer to try it.'], add: ['Inline mini-quiz (can reuse the question-bank format).'] }
}, () => {
  const q = ui('q1', '');
  return pub('grammar', `
  <section class="phead"><div class="wrap col gap-m">${crumbs([['خانه', 'home'], ['گرامر', 'grammar'], ['حال کامل استمراری']])}<div class="row gap-s">${lvl('B1')}<span class="sm mut row gap-xs">${ic('clock', 's')}۸ دقیقه مطالعه</span></div><h1 class="h-xl lat ltr" style="text-align:right;font-weight:600">Present perfect continuous</h1><p class="lead">حال کامل استمراری: برای کاری که از گذشته شروع شده و هنوز ادامه دارد.</p><div class="row wrap-r gap-s"><button type="button" class="btn sec sm">${ic('download', 's')}دانلود PDF</button><button type="button" class="btn ghost sm">${ic('copy', 's')}کپی پیوند</button></div></div></section>
  <section class="sect s"><div class="wrap split rev" style="--aside:240px;--aside-t:200px">
    <aside class="sticky dt-only col gap-s" data-wf="Table of contents"><b class="sm">در این درس</b>${['کِی استفاده می‌کنیم', 'ساختار', 'for و since', 'اشتباه‌های رایج', 'تمرین'].map((x, i) => `<a class="sm ${i === 0 ? 'tl m6' : 'mut'}" style="padding:4px 0">${x}</a>`).join('')}</aside>
    <article class="col gap-xl" data-wf="Lesson body · prose + formula + examples + quiz">
      <div class="col gap-m"><h2 class="h2">کِی استفاده می‌کنیم؟</h2><div class="prose"><p>وقتی کاری در گذشته شروع شده، تا الان ادامه داشته و احتمالاً باز هم ادامه دارد. تأکید روی «مدت» و «استمرار» است، نه نتیجه.</p></div></div>
      <div class="card flat col gap-s"><span class="xs tl m6">ساختار</span><p class="lat ltr" style="font-size:22px;text-align:left;color:var(--ink)">Subject + <b>have / has been</b> + verb<b>-ing</b></p></div>
      <div class="g" style="--c:2;--ct:2;--cm:1;gap:12px">${[['ok', 'I have been learning English for three years.', 'سه سال است که انگلیسی یاد می‌گیرم.'], ['ok', 'She has been working here since 2022.', 'از سال ۲۰۲۲ اینجا کار می‌کند.'], ['bad', 'I am learning English for three years.', 'با for و مدت زمان، حال استمراری ساده درست نیست.'], ['bad', 'I have been knowing him for years.', 'فعل‌های حالت (know, like) معمولاً استمراری نمی‌شوند.']].map(([k, e, f]) => `<div class="card s col gap-xs" style="border-color:${k === 'ok' ? '#BFE3CF' : '#F1C4C0'}"><span class="row gap-xs xs m6" style="color:var(--${k === 'ok' ? 'ok' : 'bad'})">${ic(k === 'ok' ? 'checkC' : 'x', 's')}${k === 'ok' ? 'درست' : 'نادرست'}</span><p class="lat ltr" style="font-size:16px;text-align:left">${e}</p><span class="sm mut">${f}</span></div>`).join('')}</div>
      <div class="col gap-m"><h2 class="h2">for و since</h2>${tbl(['کلمه', 'بعدش چه می‌آید', 'مثال'], [['<b class="lat">for</b>', 'مدت زمان', '<span class="lat ltr">for two hours · for a week</span>'], ['<b class="lat">since</b>', 'نقطهٔ شروع', '<span class="lat ltr">since Monday · since 2019</span>']])}</div>
      <div class="card col gap-m" data-wf="Mini quiz · instant feedback"><div class="row between"><b class="h3">تمرین سریع</b><span class="xs mut">سؤال ۱ از ۳</span></div><p class="lat ltr" style="font-size:18px;text-align:left">They ___ waiting for the bus for 20 minutes.</p><div class="opts" style="--c:3">${[['a', 'are'], ['b', 'have been'], ['c', 'has been']].map(([k, t]) => `<button type="button" class="opt-c${on(q === k)}" ${setA('q1=' + k)} style="${q && k === 'b' ? 'border-color:var(--ok);background:var(--ok-1);color:var(--ok)' : q === k && k !== 'b' ? 'border-color:var(--bad);background:var(--bad-1);color:var(--bad)' : ''}"><span class="rad"></span><span class="lat ltr">${t}</span></button>`).join('')}</div>${q ? `<div class="note ${q === 'b' ? '' : 'bad'}">${ic(q === 'b' ? 'checkC' : 'info')}<span class="sm">${q === 'b' ? 'درست است. They جمع است، پس have been.' : 'نه کاملاً. They جمع است و مدت (for 20 minutes) داریم: have been.'}</span></div>` : ''}<div class="row between"><span></span><button type="button" class="btn sec sm">سؤال بعد${ic('arrowL', 's')}</button></div></div>
      <div class="row between gap-m wrap-r"><a class="card s hov row gap-s grow" ${go('grammar-article')}>${ic('arrowR', 's')}<span class="col" style="gap:0"><span class="xs mut">درس قبل</span><b class="lat ltr" style="text-align:right">Present perfect vs past simple</b></span></a><a class="card s hov row gap-s grow" style="justify-content:flex-end" ${go('grammar-article')}><span class="col" style="gap:0;text-align:end"><span class="xs mut">درس بعد</span><b class="lat ltr" style="text-align:right">Conditionals 0–3</b></span>${ic('arrowL', 's')}</a></div>
      <div class="card navy row between wrap-r gap-m"><div class="col gap-xs"><b class="h3">می‌خواهید در کلاس تمرینش کنید؟</b><span class="sm">این ساختار در واحد ۴ دورهٔ B1 تدریس می‌شود.</span></div><a class="btn pri" ${go('course')}>دیدن دورهٔ B1</a></div>
    </article>
  </div></section>`);
});

/* ---------- library ---------- */
page('library', {
  g: 'Public site', en: 'Library', fa: 'کتابخانه', path: '/library', role: 'public',
  n: { goal: 'Give learners quick access to PDFs, audio and video for practice.', pts: ['Type tabs plus level filter; each card says what it is (type, length or size) before you open it.', 'Audio plays inline; locked items explain that they belong to a class instead of failing.', 'Students reach the same page from their dashboard; class-only files unlock when signed in.'], add: [] }
}, () => {
  const t = ui('lt', 'all'); const playing = ui('play', '1');
  const items = [['audio', 'Unit 7 · At the airport', 'B1', 'شنیداری · ۴:۱۲', false], ['pdf', 'Workbook · Units 1–4', 'B1', 'PDF · ۲٫۴ مگابایت', false], ['video', 'Pronunciation: the schwa /ə/', 'A2', 'ویدیو · ۶:۳۰', false], ['audio', 'IELTS Listening · Section 2', 'B2+', 'شنیداری · ۸:۰۵', true], ['sheet', 'Worksheet · Past simple', 'A2', 'کاربرگ · PDF', false], ['pdf', 'Vocabulary list · Travel', 'B1', 'PDF · ۴۸۰ کیلوبایت', false]];
  const icn = { audio: 'audio', pdf: 'file', video: 'play', sheet: 'note' };
  const list = items.filter(i => t === 'all' || i[0] === t);
  return pub('library', `
  <section class="phead"><div class="wrap col gap-m">${crumbs([['خانه', 'home'], ['کتابخانه']])}<div class="col gap-s"><h1 class="h1">کتابخانه</h1><p class="lead">منابع چندرسانه‌ای برای تمرین داخل و بیرون از کلاس.</p></div>${tabs([['all', 'همه', 6], ['audio', 'صوت', 2], ['pdf', 'PDF', 2], ['video', 'ویدیو', 1], ['sheet', 'کاربرگ', 1]], t, 'lt')}</div></section>
  <section class="sect s"><div class="wrap"><div class="g" style="--c:3;--ct:2;--cm:1" data-wf="Resource cards · type, level, length, action">${list.map(([k, n, l, m, lock], i) => `<div class="card col gap-m"><div class="row gap-m"><span class="ico ${k === 'audio' ? '' : 'navy'}">${ic(icn[k])}</span><div class="col grow" style="gap:0;min-width:0"><b class="lat ltr" style="text-align:right">${n}</b><span class="xs mut">${m}</span></div>${lvl(l)}</div>
    ${k === 'audio' && !lock && i === 0 ? `<div class="col gap-s"><div class="wave" aria-hidden="true">${Array.from({ length: 44 }, (_, j) => `<i class="${j < 17 ? 'p' : ''}" style="height:${20 + Math.round(Math.abs(Math.sin(j * 1.7)) * 70)}%"></i>`).join('')}</div><div class="row gap-s"><button type="button" class="btn pri sm ic" ${setA('play=' + (playing === '1' ? '0' : '1'))} aria-label="${playing === '1' ? 'توقف' : 'پخش'}">${ic(playing === '1' ? 'pause' : 'play', 's')}</button><span class="xs num mut">۱:۳۶ / ۴:۱۲</span><span class="ms-auto xs mut">سرعت ۱×</span></div></div>` : ''}
    <div class="row between">${lock ? pill(ic('lock', 's') + 'فقط زبان‌آموزان کلاس آیلتس', 'out') : '<span class="xs mut">[ترم پاییز ۱۴۰۵]</span>'}${lock ? `<a class="lnk sm" ${go('login')}>ورود</a>` : `<button type="button" class="btn ghost sm">${ic(k === 'audio' || k === 'video' ? 'play' : 'download', 's')}${k === 'audio' || k === 'video' ? 'پخش' : 'دانلود'}</button>`}</div></div>`).join('')}</div></div></section>`);
});

/* ---------- schedule ---------- */
const WEEK = [['شنبه', '۲۵ مهر'], ['یکشنبه', '۲۶ مهر'], ['دوشنبه', '۲۷ مهر'], ['سه‌شنبه', '۲۸ مهر'], ['چهارشنبه', '۲۹ مهر'], ['پنجشنبه', '۳۰ مهر'], ['جمعه', '۱ آبان']];
const EVS = [
  [0, 10, 1.5, 'A1', 'انگلیسی عمومی ۱', 'نگار امینی', 4, 'a'], [0, 16, 1, 'B1', 'کلوپ مکالمه', 'سپیده فرهمند', 3, 'a'], [0, 18, 1.5, 'B1', 'انگلیسی عمومی ۳', 'مریم صالحی', 2, 'b'],
  [1, 10, 1, 'Pre-A1', 'انگلیسی کودکان', 'نگار امینی', 1, 'a'], [1, 17, 1.5, 'A2', 'انگلیسی عمومی ۲', 'مریم صالحی', 5, 'a'], [1, 19, 2, 'B2+', 'آمادگی آیلتس', 'علی رضوانی', 1, 'c'],
  [2, 10, 1.5, 'A1', 'انگلیسی عمومی ۱', 'نگار امینی', 4, 'a'], [2, 18, 1.5, 'B1', 'انگلیسی عمومی ۳', 'مریم صالحی', 2, 'b'],
  [3, 15, 1.5, 'B2', 'انگلیسی عمومی ۴', 'کاوه نیک‌پور', 6, 'b'], [3, 17, 1.5, 'A2', 'انگلیسی عمومی ۲', 'مریم صالحی', 5, 'a'], [3, 19, 2, 'B2+', 'آمادگی آیلتس', 'علی رضوانی', 1, 'c'],
  [4, 16, 1, 'B1', 'کلوپ مکالمه', 'سپیده فرهمند', 3, 'a'], [4, 18, 1.5, 'A1', 'آلمانی مبتدی', 'حمید توکلی', 0, 'a'],
  [5, 10, 1, 'Pre-A1', 'انگلیسی کودکان', 'نگار امینی', 1, 'a'], [5, 15, 1.5, 'B2', 'انگلیسی عمومی ۴', 'کاوه نیک‌پور', 6, 'b']
];
const hhmm = h => faT(`${String(Math.floor(h)).padStart(2, '0')}:${h % 1 ? '30' : '00'}`);
function weekGrid(evs, o = {}) {
  const H0 = 9, H1 = 21, PX = 56;
  return `<div class="week" data-wf="${o.wf || 'Week grid · day columns, seats left on each block'}" style="${o.style || ''}"><div class="wh"></div>${WEEK.map(([d, n], i) => `<div class="wh${i === 0 ? ' today' : ''}">${d}<small>${n}</small></div>`).join('')}
  <div style="height:${(H1 - H0) * PX}px;position:relative">${Array.from({ length: H1 - H0 }, (_, i) => `<div class="wt" style="position:absolute;top:${i * PX}px;inset-inline:0;border:0">${hhmm(H0 + i)}</div>`).join('')}</div>
  ${WEEK.map((_, d) => `<div class="wc" style="height:${(H1 - H0) * PX}px">${evs.filter(e => e[0] === d).map(e => `<a class="ev ${e[7]}${e[6] === 0 ? ' full' : ''}${e[8] ? ' live' : ''}" ${go(o.link || 'course')} style="top:${(e[1] - H0) * PX + 3}px;height:${e[2] * PX - 6}px"><b>${e[4]}</b><span class="num">${hhmm(e[1])} · ${e[3]}</span>${e[2] > 1 ? `<br><span class="mut">${o.who ? o.who(e) : (e[6] ? fa(e[6]) + ' جای خالی' : 'تکمیل')}</span>` : ''}</a>`).join('')}</div>`).join('')}</div>`;
}
page('schedule', {
  g: 'Public site', en: 'Class schedule', fa: 'برنامهٔ کلاس‌ها', path: '/schedule', role: 'public',
  n: { goal: 'Show what runs when this week and how many seats are left.', pts: ['Desktop and tablet: Saturday-first week grid (Jalali), blocks coloured by CEFR band, seats left inside each block, full classes dimmed.', 'Phones: day chips + agenda list, because a 7-column grid is unreadable at 390 px.', 'Today is highlighted; week arrows move by week.'], add: ['Seats-left per class block (capacity and enrollment counts exist).'] }
}, () => {
  const day = +ui('day', '0');
  return pub('schedule', `
  <section class="phead"><div class="wrap col gap-m">${crumbs([['خانه', 'home'], ['برنامهٔ کلاس‌ها']])}<div class="row between wrap-r gap-l" style="align-items:flex-end"><div class="col gap-s"><h1 class="h1">برنامهٔ کلاس‌ها</h1><p class="lead">ترم پاییز ۱۴۰۵ · زمان‌ها به وقت تهران</p></div><div class="row gap-s"><button type="button" class="btn sec sm ic" aria-label="هفتهٔ قبل">${ic('chevR', 's')}</button><b class="sm num">۲۵ مهر تا ۱ آبان</b><button type="button" class="btn sec sm ic" aria-label="هفتهٔ بعد">${ic('chevL', 's')}</button></div></div>
  <div class="row wrap-r gap-s" data-wf="Filters">${chips([['all', 'همهٔ سطح‌ها'], ['A', 'A'], ['B', 'B'], ['C', 'C']], ui('sl', 'all'), 'sl')}<span class="vline dt-only"></span>${chips([['all', 'همهٔ اساتید'], ['m', 'مریم صالحی'], ['a', 'علی رضوانی']], 'all', '', 'dt-only')}</div></div></section>
  <section class="sect s"><div class="wrap col gap-m">
    ${weekGrid(EVS)}
    <div class="m-only col gap-m" data-wf="Phone · day chips + agenda list">${chips(WEEK.map(([d, n], i) => [String(i), `${d} ${n.split(' ')[0]}`]), String(day), 'day', 'scroll')}
      <div class="col gap-s">${EVS.filter(e => e[0] === day).map(e => `<a class="card s row gap-m" ${go('course')}><span class="col" style="align-items:center;min-width:52px;gap:0"><b class="num">${hhmm(e[1])}</b><span class="xs mut num">${hhmm(e[1] + e[2])}</span></span><span class="vline"></span><span class="col gap-xs grow" style="gap:2px"><span class="row gap-s">${lvl(e[3])}<b class="sm">${e[4]}</b></span><span class="xs mut">${e[5]}</span></span>${e[6] ? pill(`${fa(e[6])} جا`, e[6] < 2 ? 'warn' : 'teal') : pill('تکمیل', 'out')}</a>`).join('') || empty('cal', 'کلاسی در این روز نیست', 'روز دیگری را انتخاب کنید.')}</div></div>
    <div class="row wrap-r gap-l xs mut dt-only"><span class="row gap-xs"><i style="width:12px;height:12px;border-radius:3px;background:var(--teal-0);border-inline-start:3px solid var(--teal)"></i>سطح A</span><span class="row gap-xs"><i style="width:12px;height:12px;border-radius:3px;background:var(--navy-1);border-inline-start:3px solid var(--navy)"></i>سطح B</span><span class="row gap-xs"><i style="width:12px;height:12px;border-radius:3px;background:var(--warn-1);border-inline-start:3px solid var(--warn)"></i>آزمون‌محور</span><span>کم‌رنگ = ظرفیت تکمیل</span></div>
  </div></section>`);
});

/* ---------- verify certificate ---------- */
page('verify', {
  g: 'Public site', en: 'Verify certificate', fa: 'استعلام گواهی', path: '/verify', role: 'public',
  n: { goal: 'Let an employer or school confirm a certificate in seconds, without an account.', pts: ['One field, serial code set LTR; the optional fingerprint hides behind a disclosure.', 'Valid result looks like the certificate itself, with the frozen snapshot (name, class, attendance, grade).', 'Not-found explains what to check (letters, dashes) instead of a bare error.'], add: [] }
}, () => {
  const v = ui('v', '');
  const res = v === 'ok' ? `<div class="col gap-m" data-wf="Valid result · certificate snapshot"><div class="note" style="background:var(--ok-1);color:var(--ok)">${ic('checkC')}<b>این گواهی معتبر است.</b></div>
    <div class="card raise col gap-l" style="border-top:6px solid var(--teal)"><div class="row between wrap-r gap-m">${logo('کالج زبان')}<span class="pill teal">گواهی پایان دوره</span></div>
    <div class="col gap-xs"><span class="xs mut">این گواهی به</span><b class="h1">مهسا رضایی</b><span class="sm mut">برای گذراندن دورهٔ <b style="color:var(--ink)">انگلیسی عمومی ۳ · متوسط (B1)</b></span></div>
    <div class="g" style="--c:4;--ct:2;--cm:2;gap:12px">${[['تاریخ صدور', '۱۲ شهریور ۱۴۰۵'], ['حضور', '٪۹۲'], ['نمرهٔ نهایی', '۸۷ از ۱۰۰'], ['کلاس', 'B1-تابستان-۰۱']].map(([a, b]) => `<div class="well col" style="gap:0"><span class="xs mut">${a}</span><b class="num">${b}</b></div>`).join('')}</div>
    <div class="row between wrap-r gap-s xs mut"><span class="ltr num">CMP-20260903-7F2A91C4</span>${pill(ic('check', 's') + 'اثر انگشت داده مطابقت دارد', 'ok')}</div></div></div>`
    : v === 'bad' ? `<div class="note bad" data-wf="Not found · actionable">${ic('alert')}<div class="col gap-xs"><b>گواهی با این کد پیدا نشد.</b><span class="sm">کد را دوباره با گواهی مقایسه کنید: حروف انگلیسی بزرگ و خط تیره‌ها مهم‌اند. مثال: ATT-20260815-AB12CD34</span></div></div>` : '';
  return pub('verify', `
  <section class="sect"><div class="wrap" style="max-width:720px"><div class="col gap-l">
    <div class="col gap-s" style="align-items:center;text-align:center"><span class="ico l">${ic('shield', 'l')}</span><h1 class="h1">استعلام اصالت گواهی</h1><p class="lead" style="text-align:center">کد سریال روی گواهی را وارد کنید. نیازی به ورود نیست.</p></div>
    <form class="card raise col gap-m" data-wf="Lookup form"><div class="row gap-s m-col" style="align-items:flex-end">${'<div class="grow">' + fld('کد سریال', inp('ATT-20260815-AB12CD34', v === 'ok' ? 'CMP-20260903-7F2A91C4' : v === 'bad' ? 'CMP-2026-7F2A' : '', 'text', 'ltr' + (v === 'bad' ? ' err' : ''))) + '</div>'}<button type="button" class="btn pri" style="height:46px" ${setA('v=ok')}>بررسی اعتبار</button></div>
    <button type="button" class="lnk sm" style="align-self:flex-start" ${setA('fp=!0')}>${ic(ui('fp', '0') === '1' ? 'chevU' : 'chevD', 's')}اثر انگشت داده (اختیاری)</button>${ui('fp', '0') === '1' ? fld('اثر انگشت', inp('برای ضدجعل ساده', '', 'text', 'ltr'), 'اگر روی گواهی چاپ شده، برای اطمینان بیشتر وارد کنید.') : ''}
    <button type="button" class="xs mut" style="align-self:flex-start;text-decoration:underline" ${setA('v=bad')}>نمایش حالت «پیدا نشد»</button></form>
    ${res}
  </div></div></section>`);
});

/* ---------- login ---------- */
page('login', {
  g: 'Account', en: 'Sign in', fa: 'ورود', path: '/login', role: 'public',
  n: { goal: 'Get every role into the system quickly and recover from mistakes.', pts: ['Split layout on desktop: form + a calm brand panel that previews “your next class”. Tablet and phone: form only.', 'Show/hide password, error with role="alert" above the button, 16 px inputs on phones to avoid zoom.', 'There is no self-service reset today, so “Forgot password” says to contact reception instead of a dead link.'], add: [] }
}, () => {
  const err = ui('err') === '1', show = ui('pw') === '1';
  return `<div class="app login">
  <div class="col" style="overflow:auto;padding:28px clamp(16px,5cqw,72px)" data-scroll="login">
    <div class="row between">${logo()}<a class="lnk sm" ${go('home')}>بازگشت به سایت${ic('arrowL', 's')}</a></div>
    <div class="col gap-l" style="margin:auto 0;width:100%;max-width:420px;align-self:center;padding-block:32px" data-wf="Sign-in form">
      <div class="col gap-s"><h1 class="h1">ورود به سامانه</h1><p class="mut">با ایمیلی که مؤسسه برایتان ثبت کرده وارد شوید.</p></div>
      ${err ? `<div class="note bad" role="alert">${ic('alert')}<span class="sm">ایمیل یا رمز عبور درست نیست. اگر رمز را فراموش کرده‌اید با پذیرش تماس بگیرید.</span></div>` : ''}
      <form class="col gap-m">${fld('ایمیل', inp('name@example.com', 'student@institute.local', 'email', 'ltr' + (err ? ' err' : '')))}
      <label class="fld"><span class="row between"><span class="lbl">رمز عبور</span><button type="button" class="lnk xs" ${setA('help=!0')}>رمز را فراموش کرده‌ام</button></span><span class="inpw">${ic('key', 's')}<input class="inp ltr${err ? ' err' : ''}" type="${show ? 'text' : 'password'}" value="ChangeMe!123"><button type="button" class="btn ghost sm ic end" ${setA('pw=!0')} aria-label="${show ? 'پنهان کردن رمز' : 'نمایش رمز'}">${ic(show ? 'eyeOff' : 'eye', 's')}</button></span></label>
      ${ui('help') === '1' ? `<div class="note navy">${ic('phone')}<span class="sm">بازیابی رمز از طریق پذیرش انجام می‌شود: <b>[شمارهٔ تماس پذیرش]</b></span></div>` : ''}
      <label class="check"><input type="checkbox" checked>مرا در این دستگاه به خاطر بسپار</label>
      <a class="btn pri lg block" ${go('dash-student')}>ورود</a>
      <button type="button" class="xs mut" style="text-decoration:underline" ${setA('err=!0')}>نمایش حالت خطا</button></form>
    </div>
    <p class="xs faint">حساب ندارید؟ حساب‌ها را پذیرش می‌سازد. <a class="lnk" ${go('placement')}>درخواست تعیین سطح</a></p>
  </div>
  <div class="d-only" style="background:var(--ink);padding:40px;display:flex;flex-direction:column;justify-content:center;gap:24px;color:#C9D7E4" data-wf="Brand panel · preview of the student’s next class">
    <span class="eyebrow" style="color:var(--teal-l)">بعد از ورود</span><h2 class="h1" style="color:#fff;max-width:18ch">کلاس بعدی‌تان یک کلیک فاصله دارد</h2>
    <div class="card col gap-m" style="max-width:420px"><div class="row between">${pill('امروز ۱۸:۰۰', 'teal')}${lvl('B1')}</div><b class="h3">انگلیسی عمومی ۳ · جلسهٔ ۷</b><span class="sm mut">مریم صالحی · ${avs(D.st.slice(1, 5))} و ۴ نفر دیگر</span><span class="btn dark block">${ic('video')}ورود به کلاس</span></div>
  </div></div>`;
});

/* ---------- change password ---------- */
page('password', {
  g: 'Account', en: 'Change password', fa: 'تغییر رمز', path: '/account/password', role: 'any', defRole: 'student',
  n: { goal: 'Change password safely, including the forced-change case.', pts: ['When the account is flagged “must change password”, a banner explains why before the form.', 'Live checklist for the real rule (8+ characters) plus a strength hint; confirm field validates on blur.'], add: [] }
}, ctx => dash(ctx.role, 'password', `
  ${head('تغییر رمز عبور', 'رمز تازه باید حداقل ۸ کاراکتر باشد.', '', { crumbs: [['حساب کاربری'], ['تغییر رمز']] })}
  <div class="note warn" data-wf="Forced change banner">${ic('alert')}<span class="sm">مدیر سامانه خواسته است پیش از ادامه، رمز عبورتان را عوض کنید.</span></div>
  <form class="card col gap-l" style="max-width:560px" data-wf="Form · live rule checklist">
    ${fld('رمز فعلی', inp('', '••••••••••', 'password', 'ltr'))}
    ${fld('رمز تازه', inp('', 'Tobe-Fall-2026', 'text', 'ltr'))}
    <div class="col gap-s"><div class="row gap-xs">${[1, 1, 1, 0].map(x => `<span class="grow" style="height:6px;border-radius:3px;background:${x ? 'var(--teal)' : 'var(--line-2)'}"></span>`).join('')}</div><span class="xs mut">قدرت رمز: <b class="tl">خوب</b></span>
    <ul class="col gap-xs sm">${[['حداقل ۸ کاراکتر', 1], ['با رمز فعلی فرق دارد', 1], ['ترکیب حرف و عدد (پیشنهادی)', 1]].map(([t, ok]) => `<li class="row gap-s" style="color:${ok ? 'var(--ok)' : 'var(--muted)'}">${ic(ok ? 'checkC' : 'info', 's')}${t}</li>`).join('')}</ul></div>
    ${fld('تکرار رمز تازه', inp('', 'Tobe-Fall-2026', 'text', 'ltr'))}
    <div class="row gap-s"><button type="button" class="btn pri">ذخیرهٔ رمز تازه</button><a class="btn ghost" ${go('dash-student')}>انصراف</a></div>
  </form>`, { mtitle: 'تغییر رمز', back: 'dash-student' }));
