/* p-learn.js — student and teacher dashboards */

const greet = (name, sub) => `<div class="phd"><div class="col gap-xs grow"><span class="sm mut">${D.today}</span><h1 class="h1">سلام ${name}</h1>${sub ? `<p class="mut">${sub}</p>` : ''}</div></div>`;

/* ================= STUDENT ================= */
page('dash-student', {
  g: 'Student', en: 'Student home', fa: 'خانهٔ زبان‌آموز', path: '/dashboard', role: 'student',
  n: { goal: 'Answer “what do I do now?”: join today’s class, then homework, then progress.', pts: ['The next-class card is the hero: live state, teacher, who is inside, agenda, one big “Join class”.', 'Progress shows the real composite (attendance 20% · homework 40% · quizzes 40%).', 'Waitlist offers (48 h) surface as a banner with a countdown and accept/decline.', 'Phone: same order, one column, bottom tabs for Home, Calendar, Homework, Learn, More.'], add: ['Word bank card (new).'] }
}, () => dash('student', 'dash-student', `
  ${greet('نیما', 'امروز یک کلاس و یک تکلیف با مهلت امروز دارید.')}
  <div class="split t-stack" style="--aside:360px">
    <section class="card navy col gap-l" style="padding:26px" data-wf="Next class · the one primary action">
      <div class="row between wrap-r gap-s"><div class="row gap-s">${pill('کلاس شروع شده', 'live', true)}${lvl('B1')}</div><span class="sm" style="color:#9DB0C2">امروز · ۱۸:۰۰ تا ۱۹:۳۰</span></div>
      <div class="col gap-xs"><h2 class="h1">انگلیسی عمومی ۳ · جلسهٔ ۷</h2><span>مریم صالحی · موضوع امروز: <span class="lat ltr">At the airport</span></span></div>
      <div class="row wrap-r gap-l"><span class="row gap-s">${avs(['مریم صالحی', ...D.st.slice(1, 5)])}<span class="sm">۶ نفر داخل کلاس‌اند</span></span><span class="row gap-s sm" style="color:#9DB0C2">${ic('clock', 's')}${AGENDA.map(a => a[0]).join(' · ')}</span></div>
      <div class="row wrap-r gap-s m-col"><a class="btn pri lg" ${go('prejoin')}>${ic('video')}ورود به کلاس</a><a class="btn onnavy lg" ${go('learn')}>مواد جلسه</a></div>
    </section>
    <section class="card col gap-m" data-wf="Progress · real weighted composite">
      <div class="row between"><b class="h3">پیشرفت من</b><span class="xs mut">ترم پاییز</span></div>
      <div class="row gap-l">${ring(84, '۸۴', 'l')}<div class="col gap-s grow">${[['حضور', 92, '۲۰٪'], ['تکالیف', 78, '۴۰٪'], ['آزمون‌ها', 85, '۴۰٪']].map(([t, v, w]) => `<div class="col gap-xs"><div class="row between xs"><span class="m6">${t} <span class="faint">· وزن ${w}</span></span><b class="num">${pct(v)}</b></div>${bar(v, v < 80 ? 'warn' : '')}</div>`).join('')}</div></div>
      <p class="xs mut">برای گواهی پایان دوره: حضور ۸۰٪ و نمرهٔ نهایی ۷۰٪. شما در مسیر هستید.</p>
    </section>
  </div>
  <div class="note navy row wrap-r" data-wf="Waitlist offer · 48h">${ic('flag')}<div class="col grow" style="gap:0;min-width:200px"><b class="sm">یک جای خالی در «کلوپ مکالمه» برای شما نگه داشته‌ایم</b><span class="xs">تا ۴۱ ساعت دیگر فرصت دارید پاسخ دهید.</span></div><div class="row gap-s"><button type="button" class="btn pri sm">پذیرش ثبت‌نام</button><button type="button" class="btn ghost sm">نه، ممنون</button></div></div>
  <div class="g" style="--c:3;--ct:2;--cm:1">
    <section class="card col gap-m" data-wf="Homework due"><div class="row between"><b class="h3">تکالیف</b><a class="lnk sm" ${go('homework')}>همه</a></div>
      ${[['Writing · My last holiday', 'B1-پاییز-۰۲', '۵ ساعت مانده', 'warn', 'تحویل نشده'], ['Listening · Unit 7 worksheet', 'B1-پاییز-۰۲', '۲ روز مانده', 'teal', 'پیش‌نویس']].map(([t, c, d, tone, s]) => `<a class="row top gap-m" ${go('homework')} style="padding:12px;border-radius:12px;background:var(--paper)"><span class="ico ${tone === 'warn' ? 'warn' : ''}">${ic('inbox', 's')}</span><span class="col grow" style="gap:2px;min-width:0"><b class="sm lat ltr" style="text-align:right">${t}</b><span class="xs mut">${c} · ${s}</span></span>${pill(d, tone)}</a>`).join('')}</section>
    <section class="card col gap-m" data-wf="My classes"><div class="row between"><b class="h3">کلاس‌های من</b></div>
      ${[['B1', 'انگلیسی عمومی ۳', 'مریم صالحی', 'امروز ۱۸:۰۰', 29], ['B1', 'کلوپ مکالمه', 'سپیده فرهمند', 'چهارشنبه ۱۶:۰۰', 42]].map(([l, n, t, nx, p]) => `<a class="col gap-s" ${go('learn')} style="padding:12px;border-radius:12px;border:1px solid var(--line-2)"><span class="row gap-s">${lvl(l)}<b class="sm grow">${n}</b><span class="xs mut">${nx}</span></span><span class="xs mut">${t}</span><span class="row gap-s xs">${bar(p)}<span class="num mut" style="white-space:nowrap">${pct(p)} از دوره</span></span></a>`).join('')}</section>
    <section class="card col gap-m" data-wf="Class announcements"><div class="row between"><b class="h3">اعلان‌های کلاس</b></div>
      ${[['مریم صالحی', 'جلسهٔ دوشنبه جبرانی نداریم؛ لطفاً تکلیف را تا یکشنبه بفرستید.', 'دیروز'], ['پذیرش', 'ثبت‌نام ترم زمستان از ۱۵ آذر شروع می‌شود.', '۳ روز پیش']].map(([w, t, d]) => `<div class="row top gap-s">${av(w, 's')}<span class="col grow" style="gap:2px"><span class="xs"><b>${w}</b> · <span class="faint">${d}</span></span><span class="sm">${t}</span></span></div>`).join('')}</section>
  </div>
  <div class="g" style="--c:2;--ct:2;--cm:1">
    <section class="card row gap-m wrap-r" data-wf="Word bank (new)"><span class="ico l navy">${ic('words', 'l')}</span><div class="col grow" style="gap:2px"><b class="h3">واژه‌های من</b><span class="sm mut">۴۶ واژه · ۱۲ کارت برای مرور امروز</span></div><a class="btn sec" ${go('learn')}>مرور ۵ دقیقه‌ای</a></section>
    <section class="card row gap-m wrap-r" data-wf="Unpaid invoice"><span class="ico l warn">${ic('receipt', 'l')}</span><div class="col grow" style="gap:2px"><b class="h3">فاکتور کلوپ مکالمه</b><span class="sm mut num">${rial(18000000)} · سررسید ۳ آبان</span></div><a class="btn pri" ${go('invoices')}>پرداخت</a></section>
  </div>`, { mtitle: 'خانه' }));

page('learn', {
  g: 'Student', en: 'Learning path', fa: 'مسیر یادگیری', path: '/dashboard/classes/[classId]/learn', role: 'student',
  n: { goal: 'Show published class content in module order, and what is done.', pts: ['Modules as a vertical timeline with completion; items say what they are (file, grammar lesson, link).', 'Word bank sits beside the path on desktop and below it on phones.'], add: ['Item completion ticks and the word bank are new; ordering and publishing already exist.'] }
}, () => dash('student', 'learn', `
  ${head('مسیر یادگیری', 'انگلیسی عمومی ۳ · B1-پاییز-۰۲ · محتوای منتشرشده به ترتیب ماژول', `<a class="btn sec" ${go('dash-student')}>${ic('arrowR', 's')}بازگشت</a>`, { crumbs: [['کلاس‌های من', 'dash-student'], ['انگلیسی عمومی ۳']] })}
  <div class="split t-stack" style="--aside:340px">
    <div class="col gap-m" data-wf="Module timeline">${[['Life stories', 'done', [['file', 'Workbook · Unit 1', 'PDF', 1], ['note', 'Present perfect vs past simple', 'درس گرامر', 1], ['audio', 'Unit 1 listening', 'صوت · ۳:۴۰', 1]]], ['Plans & predictions', 'now', [['note', 'will vs going to', 'درس گرامر', 1], ['audio', 'Unit 2 listening', 'صوت · ۴:۰۵', 0], ['link', 'BBC Learning English · Future forms', 'لینک خارجی', 0]]], ['Travel', 'next', [['file', 'Workbook · Unit 3', 'PDF', 0]]]].map(([t, st, items], i) => `<section class="card col gap-m" style="${st === 'next' ? 'opacity:.75' : ''}"><div class="row gap-m"><span class="ico ${st === 'done' ? 'ok' : st === 'now' ? '' : 'navy'}">${st === 'done' ? ic('check') : `<b class="lat">${i + 1}</b>`}</span><div class="col grow" style="gap:0"><b class="lat ltr h3" style="text-align:right">${t}</b><span class="xs mut">ماژول ${fa(i + 1)} · ${fa(items.filter(x => x[3]).length)} از ${fa(items.length)} انجام شد</span></div>${st === 'now' ? pill('در حال یادگیری', 'teal') : st === 'done' ? pill('کامل', 'ok') : pill('بعدی', 'out')}</div>
      <ul class="list">${items.map(([ic_, n, m, d]) => `<li class="row gap-m"><span style="color:${d ? 'var(--ok)' : 'var(--faint)'}">${ic(d ? 'checkC' : 'rec', 's')}</span><span class="ico navy" style="width:32px;height:32px;border-radius:9px">${ic(ic_ === 'link' ? 'ext' : ic_, 's')}</span><span class="col grow" style="gap:0;min-width:0"><span class="sm m6 lat ltr" style="text-align:right">${n}</span><span class="xs mut">${m}</span></span><a class="btn ghost sm" ${go(ic_ === 'note' ? 'grammar-article' : 'library')}>مشاهده</a></li>`).join('')}</ul></section>`).join('')}</div>
    <aside class="col gap-m sticky">
      <div class="card col gap-m" data-wf="Word bank flashcard"><div class="row between"><b class="h3">واژه‌های من</b><span class="xs mut">۱۲ کارت امروز</span></div>
        <button type="button" class="col gap-xs" style="align-items:center;padding:32px 16px;border-radius:14px;background:var(--teal-0)" ${setA('fl=' + (ui('fl') === '1' ? '0' : '1'))}>${ui('fl') === '1' ? '<b class="h2">توقف بین دو پرواز</b><span class="sm mut lat ltr">We had a six-hour layover.</span>' : '<span class="lat" style="font-size:30px;font-weight:600;color:var(--ink)">layover</span><span class="xs mut">برای دیدن معنی بزنید</span>'}</button>
        <div class="row gap-s"><button type="button" class="btn sec sm grow">دوباره</button><button type="button" class="btn sec sm grow">سخت</button><button type="button" class="btn soft sm grow">آسان</button></div></div>
      <div class="card col gap-s"><b class="h4">آزمون‌های این کلاس</b><div class="row between sm"><span class="lat ltr">Unit 1 check</span>${pill('۸۵٪', 'ok')}</div><div class="row between sm"><span class="lat ltr">Unit 2 check</span>${pill('باز تا ۳۰ مهر', 'teal')}</div></div>
    </aside>
  </div>`, { mtitle: 'مسیر یادگیری', back: 'dash-student' }));

page('homework', {
  g: 'Student', en: 'Homework inbox', fa: 'صندوق تکالیف', path: '/dashboard/homework', role: 'student',
  n: { goal: 'See what is due, submit it, and read feedback.', pts: ['Open/Past tabs; each card shows countdown, score, late-allowed and status as pills.', 'Submission opens in a side drawer (full screen on phones) with text, file (≤10 MB) or link, plus draft/submit.', 'Past work shows the rubric (content, organisation, language) and teacher feedback.'], add: [] }
}, () => {
  const t = ui('ht', 'open'); const open = ui('hw') === '1';
  const items = t === 'open'
    ? [['Writing · My last holiday', 'B1-پاییز-۰۲', 'امروز ۲۳:۵۹', '۵ ساعت مانده', 'warn', 'تحویل نشده', '۲۰', 1], ['Listening · Unit 7 worksheet', 'B1-پاییز-۰۲', 'دوشنبه ۲۷ مهر', '۲ روز مانده', 'teal', 'پیش‌نویس', '۱۰', 0]]
    : [['Speaking · Record a 1-minute intro', 'کلوپ مکالمه', '۱۸ مهر', 'گذشته', '', 'نمره: ۱۸ از ۲۰', '۲۰', 0], ['Writing · An email to a friend', 'B1-پاییز-۰۲', '۱۴ مهر', 'گذشته', '', 'نمره: ۱۷ از ۲۰', '۲۰', 1], ['Grammar · Unit 1 exercises', 'B1-پاییز-۰۲', '۷ مهر', 'گذشته', '', 'با تأخیر · ۸ از ۱۰', '۱۰', 1]];
  const drawer = open ? `<div class="ov" role="dialog" aria-label="تحویل تکلیف"><div class="scrim" ${setA('hw=')}></div><div class="drawer" data-wf="Submission drawer · text, file or link; draft then submit">
    <div class="row between"><div class="col" style="gap:0"><span class="xs mut">B1-پاییز-۰۲ · نمرهٔ کل ۲۰</span><b class="h2 lat ltr" style="text-align:right">Writing · My last holiday</b></div><button type="button" class="btn ghost ic" ${setA('hw=')} aria-label="بستن">${ic('x')}</button></div>
    <div class="row wrap-r gap-s">${pill('مهلت: امروز ۲۳:۵۹', 'warn')}${pill('تحویل با تأخیر مجاز است', 'out')}${pill('نوع تحویل: متن یا فایل', 'out')}</div>
    <div class="well col gap-xs"><b class="sm">دستور کار</b><p class="sm">Write 120–150 words about your last holiday. Use the past simple and at least three words from Unit 7.</p></div>
    ${segc([['text', 'نوشتن متن'], ['file', 'آپلود فایل'], ['link', 'لینک']], ui('sub', 'text'), 'sub')}
    ${ui('sub', 'text') === 'text' ? `<label class="fld"><span class="row between"><span class="lbl">متن شما</span><span class="xs mut num">۹۸ کلمه</span></span><textarea class="inp ltr lat" rows="8" style="font-size:15px">Last summer I went to Shiraz with my family. We had a long layover in Tehran, so we checked in at a small hotel near the airport…</textarea></label>` : ui('sub') === 'file' ? `<div class="drop">${ic('upload', 'l')}<b>فایل را اینجا رها کنید یا انتخاب کنید</b><span class="xs mut">PDF، Word، متن، صوت (mp3, m4a, wav) · حداکثر ۱۰ مگابایت</span><button type="button" class="btn sec sm">انتخاب فایل</button></div>` : fld('لینک', inp('https://', '', 'url', 'ltr'))}
    <div class="row gap-s" style="margin-top:auto"><button type="button" class="btn sec grow">ذخیرهٔ پیش‌نویس</button><button type="button" class="btn pri grow" ${setA('hw=;sent=1')}>ارسال تکلیف</button></div>
    <p class="xs mut">بعد از ارسال، تا قبل از تصحیح استاد می‌توانید دوباره ارسال کنید.</p></div></div>` : '';
  return dash('student', 'homework', `
    ${head('صندوق تکالیف', 'تکالیف همهٔ کلاس‌های شما')}
    ${tabs([['open', 'باز', 2], ['past', 'گذشته', 3]], t, 'ht')}
    <div class="col gap-s" data-wf="Assignment cards · countdown, status, score">${items.map(([n, c, due, left, tone, st, tot, late]) => `<div class="card s row gap-m wrap-r"><span class="ico ${tone === 'warn' ? 'warn' : t === 'past' ? 'ok' : ''}">${ic(t === 'past' ? 'checkC' : 'inbox')}</span><div class="col grow" style="gap:2px;min-width:220px"><b class="lat ltr" style="text-align:right">${n}</b><span class="xs mut">${c} · مهلت ${due} · نمرهٔ کل ${tot}${late ? ' · تأخیر مجاز' : ''}</span></div><div class="row gap-s">${left !== 'گذشته' ? pill(left, tone) : ''}${pill(st, st.startsWith('نمره') ? 'ok' : st.includes('تأخیر') ? 'warn' : st === 'پیش‌نویس' ? 'navy' : '')}<button type="button" class="btn ${t === 'open' ? 'pri' : 'sec'} sm" ${setA('hw=1')}>${t === 'open' ? 'مشاهده و تحویل' : 'دیدن بازخورد'}</button></div></div>`).join('')}</div>
    ${ui('sent') === '1' ? toast('تکلیف ارسال شد. استاد پس از تصحیح نمره می‌دهد.') : ''}`, { mtitle: 'تکالیف', over: drawer });
});

page('invoices', {
  g: 'Student', en: 'My invoices', fa: 'فاکتورهای من', path: '/dashboard/invoices', role: 'student',
  n: { goal: 'Know what I owe, pay it, and get receipts.', pts: ['Balance summary first; invoices show paid vs remaining as a bar, so partial payments are obvious.', 'PDF invoice and receipt per row; “Pay online” only when the gateway flag is on.', 'Table on desktop/tablet, stacked cards on phones.'], add: [] }
}, () => dash('student', 'invoices', `
  ${head('فاکتورهای من', 'شهریه و پرداخت‌های ترم‌های شما')}
  <div class="g" style="--c:3;--ct:3;--cm:1" data-wf="Balance summary">${kpi('مانده بدهی', rial(18000000), 'سررسید بعدی ۳ آبان', 'alert', 'warn')}${kpi('پرداخت‌شده در این ترم', rial(36000000), '۲ پرداخت', 'checkC', 'ok')}${kpi('فاکتورهای باز', '۱', 'کلوپ مکالمه', 'receipt', 'navy')}</div>
  ${tbl([{ h: 'فاکتور' }, { h: 'کلاس' }, { h: 'سررسید' }, { h: 'مبلغ', e: 1 }, { h: 'پرداخت' }, { h: 'وضعیت' }, { h: '' }], [
    [`<b class="num ltr">INV-1405-0188</b>`, 'کلوپ مکالمه', '۳ آبان ۱۴۰۵', `<span class="num">${rial(18000000)}</span>`, `<div class="row gap-s" style="min-width:120px">${bar(0)}<span class="xs mut">۰٪</span></div>`, pill('صادرشده', 'navy'), `<span class="row gap-xs"><a class="btn pri xs" ${go('payment-sandbox')}>پرداخت آنلاین</a><button type="button" class="btn ghost xs ic" aria-label="PDF فاکتور">${ic('download', 's')}</button></span>`],
    [`<b class="num ltr">INV-1405-0142</b>`, 'انگلیسی عمومی ۳', '۱۵ مهر ۱۴۰۵', `<span class="num">${rial(36000000)}</span>`, `<div class="row gap-s" style="min-width:120px">${bar(100)}<span class="xs mut">۱۰۰٪</span></div>`, pill('پرداخت‌شده', 'ok'), `<span class="row gap-xs"><button type="button" class="btn ghost xs">${ic('receipt', 's')}رسید</button><button type="button" class="btn ghost xs ic" aria-label="PDF فاکتور">${ic('download', 's')}</button></span>`],
    [`<b class="num ltr">INV-1405-0061</b>`, 'انگلیسی عمومی ۲', '۲۰ تیر ۱۴۰۵', `<span class="num">${rial(34000000)}</span>`, `<div class="row gap-s" style="min-width:120px">${bar(100)}<span class="xs mut">۱۰۰٪</span></div>`, pill('پرداخت‌شده', 'ok'), `<span class="row gap-xs"><button type="button" class="btn ghost xs">${ic('receipt', 's')}رسید</button><button type="button" class="btn ghost xs ic" aria-label="PDF فاکتور">${ic('download', 's')}</button></span>`]
  ], { wf: 'Invoices · table → cards on phones' })}
  <div class="note navy">${ic('info')}<span class="sm">پرداخت حضوری یا کارت‌به‌کارت را پذیرش ثبت می‌کند و رسید همین‌جا نمایش داده می‌شود.</span></div>`, { mtitle: 'فاکتورها' }));

page('payment-sandbox', {
  g: 'Student', en: 'Payment gateway (sandbox)', fa: 'درگاه پرداخت آزمایشی', path: '/dashboard/payments/sandbox', role: 'student',
  n: { goal: 'Test the online payment round-trip without a real PSP.', pts: ['Unmissable “test gateway” banner; amount and invoice repeated; success and cancel lead to clear outcomes.', 'Same layout a real gateway hand-off would use, so it can be swapped later.'], add: [] }
}, () => {
  const r = ui('pay', '');
  return `<div class="app" style="height:100%;overflow:auto;background:var(--paper)" data-scroll="pay"><div style="background:var(--warn-1);color:var(--warn);padding:10px 16px;text-align:center;font-weight:600;font-size:13.5px" data-wf="Sandbox banner">${ic('alert', 's')} درگاه آزمایشی محلی · بدون پرداخت واقعی · فقط برای تست</div>
  <div style="max-width:520px;margin:0 auto;padding:40px 16px" class="col gap-l">
    <div class="row between">${logo('درگاه پرداخت')}<span class="xs mut ltr num">Authority: SBX-7F2A-91C4</span></div>
    ${r === 'ok' ? `<div class="card col gap-m" style="align-items:center;text-align:center"><span class="ico l ok" style="width:64px;height:64px;border-radius:50%">${ic('check', 'xl')}</span><b class="h2">پرداخت sandbox با موفقیت ثبت شد</b><p class="sm mut">فاکتور INV-1405-0188 پرداخت‌شده علامت خورد و ثبت‌نام فعال شد.</p><a class="btn pri block" ${go('invoices')}>بازگشت به فاکتورها</a></div>`
      : r === 'no' ? `<div class="card col gap-m" style="align-items:center;text-align:center"><span class="ico l bad" style="width:64px;height:64px;border-radius:50%">${ic('x', 'xl')}</span><b class="h2">پرداخت لغو شد</b><p class="sm mut">فاکتور بدون تغییر ماند. می‌توانید دوباره تلاش کنید.</p><div class="row gap-s" style="width:100%"><button type="button" class="btn pri grow" ${setA('pay=')}>تلاش دوباره</button><a class="btn sec grow" ${go('invoices')}>فاکتورها</a></div></div>`
        : `<div class="card raise col gap-l" data-wf="Payment summary + outcome buttons"><div class="col gap-xs" style="align-items:center;text-align:center"><span class="xs mut">مبلغ قابل پرداخت</span><b class="h-xl num" style="font-size:36px">۱۸٬۰۰۰٬۰۰۰ <small style="font-size:16px">ریال</small></b></div><dl class="kv"><dt>پذیرنده</dt><dd>کالج زبان tobe</dd><dt>فاکتور</dt><dd class="ltr num" style="text-align:left">INV-1405-0188</dd><dt>بابت</dt><dd>شهریهٔ کلوپ مکالمه</dd></dl><div class="col gap-s"><button type="button" class="btn pri lg block" ${setA('pay=ok')}>پرداخت موفق</button><button type="button" class="btn sec lg block" ${setA('pay=no')}>لغو / ناموفق</button></div></div>`}
  </div></div>`;
});

page('placement-test', {
  g: 'Student', en: 'Placement test', fa: 'آزمون تعیین سطح', path: '/dashboard/placement', role: 'student',
  n: { goal: 'Take the online multiple-choice test with focus, then see a recommended level.', pts: ['One question per screen, big option targets, question map to jump back, progress bar.', 'Result explains the CEFR level in can-do terms and says enrollment is confirmed by staff.', 'Completed attempts are read-only, as today.'], add: [] }
}, () => {
  const q = +ui('pq', '7'); const a = ui('a' + q, ''); const res = ui('res') === '1';
  if (res) return dash('student', 'placement-test', `
    <div class="card col gap-l" style="max-width:760px;margin-inline:auto;width:100%" data-wf="Result · recommended level">
      <div class="col gap-s" style="align-items:center;text-align:center"><span class="xs mut">سطح پیشنهادی شما</span>${lvl('B1', 'l')}<h1 class="h1">متوسط · B1</h1><p class="lead" style="text-align:center">${CANDO[2][2]}</p></div>
      <div class="ladder" style="grid-template-columns:repeat(6,minmax(0,1fr));gap:6px">${CANDO.map(([l], i) => `<div class="col gap-xs" style="align-items:center"><span style="height:${16 + i * 10}px;width:100%;border-radius:6px;background:${i === 2 ? 'var(--teal)' : i < 2 ? 'var(--teal-1)' : 'var(--line-2)'}"></span><span class="lat xs ${i === 2 ? 'b' : 'mut'}">${l}</span></div>`).join('')}</div>
      <div class="note navy">${ic('info')}<span class="sm">پذیرش نتیجه را می‌بیند و کلاس هم‌سطح با جای خالی را به شما پیشنهاد می‌دهد. نتیجهٔ این آزمون دیگر قابل تغییر نیست.</span></div>
      <div class="row wrap-r gap-s" style="justify-content:center"><a class="btn pri" ${go('courses')}>دوره‌های B1</a><a class="btn sec" ${go('dash-student')}>بازگشت به خانه</a></div></div>`, { mtitle: 'نتیجهٔ آزمون' });
  return dash('student', 'placement-test', `
    <div class="col gap-l" style="max-width:820px;margin-inline:auto;width:100%">
    <div class="col gap-s" data-wf="Progress"><div class="row between"><b class="h3">آزمون تعیین سطح · انگلیسی</b><span class="sm mut num">سؤال ${fa(q)} از ۲۰</span></div>${bar(q / 20 * 100)}</div>
    <section class="card raise col gap-l" style="padding:28px" data-wf="One question per screen">
      <span class="xs mut">گزینهٔ درست را انتخاب کنید</span>
      <p class="lat ltr" style="font-size:22px;line-height:1.6;text-align:left;color:var(--ink)">If I ___ more time, I would learn another language.</p>
      <div class="opts" style="--c:2">${[['a', 'have'], ['b', 'had'], ['c', 'will have'], ['d', 'would have']].map(([k, t]) => `<button type="button" class="opt-c${on(a === k)}" ${setA('a' + q + '=' + k)}><span class="rad"></span><span class="lat ltr" style="font-size:16px">${t}</span></button>`).join('')}</div>
      <div class="row between"><button type="button" class="btn sec" ${setA('pq=' + Math.max(1, q - 1))}>${ic('arrowR')}قبلی</button>${q < 20 ? `<button type="button" class="btn pri" ${setA('pq=' + (q + 1))}>بعدی${ic('arrowL')}</button>` : `<button type="button" class="btn pri" ${setA('res=1')}>ارسال و ذخیرهٔ سطح</button>`}</div>
    </section>
    <div class="col gap-s" data-wf="Question map"><span class="xs mut">نقشهٔ سؤال‌ها · پاسخ‌داده‌ها پررنگ‌اند</span><div class="row wrap-r gap-xs">${Array.from({ length: 20 }, (_, i) => `<button type="button" class="btn xs ic ${i + 1 === q ? 'dark' : i + 1 < q || ui('a' + (i + 1)) ? 'soft' : 'sec'}" ${setA('pq=' + (i + 1))} aria-label="سؤال ${fa(i + 1)}">${fa(i + 1)}</button>`).join('')}</div></div>
    <button type="button" class="lnk sm" style="align-self:flex-start" ${setA('res=1')}>پیش‌نمایش صفحهٔ نتیجه</button>
    </div>`, { mtitle: 'آزمون تعیین سطح', back: 'dash-student' });
});

/* calendar: student or teacher, depending on how you arrived */
page('calendar', {
  g: 'Teacher', en: 'Calendar', fa: 'تقویم', path: '/dashboard/calendar', role: 'any', defRole: 'teacher',
  n: { goal: 'See my sessions for the week and act on the one that matters now.', pts: ['Week grid on desktop and tablet; agenda list on phones.', 'A live session is red and carries its action: “Start live session” for teachers, “Join” for students.', 'Selecting a session opens a detail card with attendance and make-up actions for teachers.', 'Opens in the role you arrived from (student nav or teacher nav).'], add: [] }
}, ctx => {
  const T = ctx.role !== 'student';
  const ev = T ? [[0, 18, 1.5, 'B1', 'B1-پاییز-۰۲ · جلسهٔ ۷', '', 0, 'b', 1], [0, 16, 1, 'B1', 'کلوپ مکالمه', '', 0, 'a'], [1, 17, 1.5, 'A2', 'A2-پاییز-۰۱ · جلسهٔ ۷', '', 0, 'a'], [2, 18, 1.5, 'B1', 'B1-پاییز-۰۲ · جلسهٔ ۸', '', 0, 'b'], [3, 17, 1.5, 'A2', 'A2-پاییز-۰۱ · جلسهٔ ۸', '', 0, 'a'], [4, 16, 1, 'B1', 'کلوپ مکالمه', '', 0, 'a'], [5, 11, 1.5, 'B1', 'جبرانی B1 · جلسهٔ ۵', '', 0, 'c']]
    : [[0, 18, 1.5, 'B1', 'انگلیسی عمومی ۳', '', 0, 'b', 1], [2, 18, 1.5, 'B1', 'انگلیسی عمومی ۳', '', 0, 'b'], [4, 16, 1, 'B1', 'کلوپ مکالمه', '', 0, 'a']];
  const detail = `<section class="card col gap-m" data-wf="Session detail · actions by role"><div class="row between">${pill('در حال برگزاری', 'live', true)}${lvl('B1')}</div><b class="h3">${T ? 'B1-پاییز-۰۲ · جلسهٔ ۷ از ۲۴' : 'انگلیسی عمومی ۳ · جلسهٔ ۷'}</b><dl class="kv"><dt>زمان</dt><dd>امروز ۱۸:۰۰ تا ۱۹:۳۰</dd><dt>${T ? 'زبان‌آموزان' : 'استاد'}</dt><dd>${T ? '۸ نفر · ۶ نفر آنلاین' : 'مریم صالحی'}</dd><dt>وضعیت</dt><dd>برگزاری آنلاین</dd></dl>
    ${T ? `<a class="btn pri block" ${go('class-live-teacher')}>${ic('video')}ادامهٔ جلسهٔ زنده</a><div class="row gap-s"><a class="btn sec sm grow" ${go('attendance')}>${ic('checkC', 's')}حضور و غیاب</a><button type="button" class="btn sec sm grow">${ic('plus', 's')}جلسهٔ جبرانی</button></div>` : `<a class="btn pri block" ${go('prejoin')}>${ic('video')}ورود به کلاس</a>`}</section>`;
  return dash(ctx.role, 'calendar', `
    ${head('تقویم', 'هفتهٔ ۲۵ مهر تا ۱ آبان ۱۴۰۵', `${segc([['w', 'هفته'], ['m', 'ماه'], ['l', 'فهرست']], ui('cv', 'w'), 'cv')}<span class="row gap-xs"><button type="button" class="btn sec sm ic" aria-label="هفتهٔ قبل">${ic('chevR', 's')}</button><button type="button" class="btn sec sm">امروز</button><button type="button" class="btn sec sm ic" aria-label="هفتهٔ بعد">${ic('chevL', 's')}</button></span>`)}
    <div class="split t-stack" style="--aside:320px">
      <div class="col gap-m">${weekGrid(ev, { link: T ? 'class-live-teacher' : 'prejoin', who: e => e[8] ? 'زنده' : '' })}
        <div class="m-only col gap-m" data-wf="Phone · agenda by day">${WEEK.map(([d, n], i) => { const es = ev.filter(e => e[0] === i); return es.length ? `<div class="col gap-s"><b class="sm ${i === 0 ? 'tl' : ''}">${d} ${n}${i === 0 ? ' · امروز' : ''}</b>${es.map(e => `<a class="card s row gap-m" ${go(e[8] ? (T ? 'class-live-teacher' : 'prejoin') : 'calendar')} style="${e[8] ? 'border-color:var(--live)' : ''}"><span class="col" style="min-width:48px;gap:0"><b class="num">${hhmm(e[1])}</b><span class="xs mut num">${hhmm(e[1] + e[2])}</span></span><span class="vline"></span><span class="col grow" style="gap:2px"><b class="sm">${e[4]}</b><span class="xs mut">${e[3]}</span></span>${e[8] ? pill('زنده', 'live', true) : ''}</a>`).join('')}</div>` : ''; }).join('')}</div>
      </div>
      <aside class="col gap-m sticky dt-only">${detail}<div class="card col gap-s"><b class="h4">این هفته</b><div class="row between sm"><span>جلسه</span><b class="num">${fa(ev.length)}</b></div><div class="row between sm"><span>ساعت تدریس</span><b class="num">${fa(T ? 10 : 4)}</b></div></div></aside>
    </div>`, { mtitle: 'تقویم' });
});

/* ================= TEACHER ================= */
page('dash-teacher', {
  g: 'Teacher', en: 'Teacher home', fa: 'خانهٔ استاد', path: '/dashboard', role: 'teacher',
  n: { goal: 'Start today’s class on time and clear the grading and attendance queue.', pts: ['Today timeline with a countdown and “Start live session” on the next session.', 'To-do list merges ungraded work, unconfirmed attendance suggestions and waitlist events.', 'Class cards show fill, average attendance and quick links into the class workspace.', 'Announcement composer stays one card (existing feature).'], add: [] }
}, () => dash('teacher', 'dash-teacher', `
  ${greet('مریم', 'امروز دو جلسه دارید؛ جلسهٔ بعدی ۱۲ دقیقهٔ دیگر شروع می‌شود.')}
  <div class="split t-stack" style="--aside:380px">
    <section class="card col gap-m" data-wf="Today · next session first">
      <div class="row between"><b class="h3">امروز</b><span class="xs mut">${D.today}</span></div>
      <div class="card navy col gap-m" style="padding:20px"><div class="row between wrap-r gap-s"><div class="row gap-s">${pill('۱۲ دقیقه تا شروع', 'teal')}${lvl('B1')}</div><span class="sm" style="color:#9DB0C2">۱۸:۰۰ تا ۱۹:۳۰</span></div><b class="h2">B1-پاییز-۰۲ · جلسهٔ ۷ از ۲۴</b><span class="sm">موضوع: <span class="lat ltr">At the airport</span> · ۸ زبان‌آموز · ۲ نفر در لیست انتظار ترم</span><div class="row wrap-r gap-s m-col"><a class="btn pri" ${go('class-live-teacher')}>${ic('video')}شروع جلسهٔ زنده</a><a class="btn onnavy" ${go('modules')}>برنامهٔ جلسه</a></div></div>
      <div class="row gap-m" style="padding:12px;border-radius:12px;background:var(--paper)"><span class="col" style="min-width:52px;gap:0"><b class="num">۱۶:۰۰</b><span class="xs mut">برگزار شد</span></span><span class="col grow" style="gap:0"><b class="sm">کلوپ مکالمه · جلسهٔ ۴</b><span class="xs mut">حضور: پیشنهاد سیستم آماده است</span></span><a class="btn sec sm" ${go('attendance')}>تأیید حضور</a></div>
    </section>
    <section class="card col gap-m" data-wf="To-do queue">
      <b class="h3">کارهای مانده</b>
      ${[['inbox', 'warn', '۵ تکلیف منتظر تصحیح', 'Writing · My last holiday', 'grade'], ['checkC', '', 'حضور جلسهٔ ۶ تأیید نشده', 'B1-پاییز-۰۲ · پیشنهاد از کلاس آنلاین', 'attendance'], ['quiz', 'navy', 'آزمونک واحد ۷ منتشر نشده', 'پیش‌نویس · ۸ سؤال', 'quizzes']].map(([i, tone, t, s, to]) => `<a class="row gap-m" ${go(to)} style="padding:12px;border-radius:12px;border:1px solid var(--line-2)"><span class="ico ${tone}">${ic(i, 's')}</span><span class="col grow" style="gap:0;min-width:0"><b class="sm">${t}</b><span class="xs mut">${s}</span></span>${ic('chevL', 's')}</a>`).join('')}
    </section>
  </div>
  <section class="col gap-m" data-wf="My classes"><div class="row between"><h2 class="h2">کلاس‌های من</h2></div>
    <div class="g" style="--c:3;--ct:2;--cm:1">${[['B1', 'B1-پاییز-۰۲', 'انگلیسی عمومی ۳', 8, 94, 'شنبه و دوشنبه ۱۸:۰۰'], ['A2', 'A2-پاییز-۰۱', 'انگلیسی عمومی ۲', 7, 88, 'یکشنبه و سه‌شنبه ۱۷:۰۰'], ['B1', 'SC-پاییز-۰۱', 'کلوپ مکالمه', 6, 81, 'شنبه و چهارشنبه ۱۶:۰۰']].map(([l, code, n, s, att, w]) => `<div class="card col gap-m"><div class="row gap-s">${lvl(l)}<div class="col grow" style="gap:0"><b>${n}</b><span class="xs mut">${code}</span></div></div><span class="sm mut row gap-xs">${ic('clock', 's')}${w}</span><div class="g" style="--c:2;--ct:2;--cm:2;gap:10px"><div class="col gap-xs"><span class="xs mut">ظرفیت</span><span class="row gap-s">${bar(s * 10)}<b class="xs num">${fa(s)}/۱۰</b></span></div><div class="col gap-xs"><span class="xs mut">میانگین حضور</span><span class="row gap-s">${bar(att, att < 85 ? 'warn' : '')}<b class="xs num">${pct(att)}</b></span></div></div><div class="row wrap-r gap-xs"><a class="btn sec xs" ${go('modules')}>ماژول‌ها</a><a class="btn sec xs" ${go('assignments')}>تکالیف</a><a class="btn sec xs" ${go('gradebook')}>دفتر نمره</a></div></div>`).join('')}</div></section>
  <section class="card col gap-m" style="max-width:760px" data-wf="Class announcement composer"><b class="h3">اعلان به کلاس</b><div class="row wrap-r gap-m" style="align-items:flex-end"><div style="flex:1 1 180px">${fld('کلاس', sel(['B1-پاییز-۰۲', 'A2-پاییز-۰۱', 'SC-پاییز-۰۱']))}</div><div style="flex:3 1 260px">${fld('متن', inp('مثلاً جلسهٔ دوشنبه ساعت ۱۸:۳۰ شروع می‌شود'))}</div></div><div><button type="button" class="btn pri">انتشار اعلان</button></div></section>`, { mtitle: 'کلاس‌های من' }));

page('modules', {
  g: 'Teacher', en: 'Class modules', fa: 'ماژول‌های کلاس', path: '/dashboard/classes/[classId]/modules', role: 'teacher',
  n: { goal: 'Build the class learning path: order modules and items, publish when ready.', pts: ['Class workspace header with tabs is shared by every class page, so teachers stop jumping through the sidebar.', 'Drag handles for modules and items; published state is a switch on each.', '“Preview as student” opens the learning path view.'], add: ['Class workspace tabs (front-end only).'] }
}, () => dash('teacher', 'modules', `
  ${classHead('modules')}
  <div class="row between wrap-r gap-s"><h2 class="h2">ماژول‌ها</h2><div class="row gap-s"><a class="btn sec" ${go('learn')}>${ic('eye', 's')}پیش‌نمایش زبان‌آموز</a><button type="button" class="btn pri">${ic('plus', 's')}ماژول تازه</button></div></div>
  <div class="col gap-m" data-wf="Module list · drag to reorder, publish switches">${[['Life stories', 1, [['file', 'Workbook · Unit 1', 1], ['note', 'Present perfect vs past simple', 1], ['audio', 'Unit 1 listening', 1]]], ['Plans & predictions', 1, [['note', 'will vs going to', 1], ['audio', 'Unit 2 listening', 1], ['ext', 'BBC Learning English · Future forms', 0]]], ['Travel', 0, [['file', 'Workbook · Unit 3', 0], ['audio', 'Unit 7 · At the airport', 0]]]].map(([t, pub_, items], i) => `<section class="card col gap-m"><div class="row gap-m"><span class="faint" style="cursor:grab" aria-label="جابه‌جایی">${ic('drag')}</span><span class="lat" style="color:var(--faint);font-size:18px">${i + 1}</span><b class="h3 lat ltr grow" style="text-align:right">${t}</b>${pub_ ? pill('منتشرشده', 'ok') : pill('پیش‌نویس')}${sw(!!pub_, 'انتشار ماژول')}<button type="button" class="btn ghost sm ic" aria-label="گزینه‌ها">${ic('moreV', 's')}</button></div>
    <ul class="col gap-xs">${items.map(([k, n, p]) => `<li class="row gap-m" style="padding:10px 12px;border-radius:10px;background:var(--paper)"><span class="faint">${ic('drag', 's')}</span><span class="ico navy" style="width:30px;height:30px;border-radius:8px">${ic(k, 's')}</span><span class="sm m6 grow lat ltr" style="text-align:right">${n}</span><span class="xs mut">${k === 'note' ? 'درس گرامر' : k === 'ext' ? 'لینک خارجی' : 'فایل کتابخانه'}</span>${sw(!!p, 'انتشار آیتم')}</li>`).join('')}</ul>
    <div class="row wrap-r gap-s"><button type="button" class="btn ghost sm">${ic('folder', 's')}فایل از کتابخانه</button><button type="button" class="btn ghost sm">${ic('note', 's')}درس گرامر</button><button type="button" class="btn ghost sm">${ic('link', 's')}لینک</button></div></section>`).join('')}</div>`, { mtitle: 'ماژول‌ها', back: 'dash-teacher' }));

page('assignments', {
  g: 'Teacher', en: 'Assignments', fa: 'تکالیف کلاس', path: '/dashboard/classes/[classId]/assignments', role: 'teacher',
  n: { goal: 'Create assignments and see submission progress at a glance.', pts: ['Table shows submitted/total as a bar and how many wait for grading.', 'Create/edit in a side drawer: due date (Jalali picker), total score, late allowed, submission type, writing rubric.'], add: [] }
}, () => {
  const d = ui('new') === '1';
  const drawer = d ? `<div class="ov" role="dialog" aria-label="تکلیف تازه"><div class="scrim" ${setA('new=')}></div><div class="drawer" data-wf="Create assignment drawer">
    <div class="row between"><b class="h2">تکلیف تازه</b><button type="button" class="btn ghost ic" ${setA('new=')} aria-label="بستن">${ic('x')}</button></div>
    ${fld('عنوان', inp('', 'Writing · Plan your dream trip'))}${fld('دستور کار', area('', 'Write 150 words about your dream trip. Use at least four words from Unit 7.', 4))}
    <div class="fgrid">${fld('مهلت', `<span class="inpw">${ic('cal', 's')}<input class="inp" value="۲۸ مهر ۱۴۰۵ · ۲۳:۵۹"></span>`)}${fld('نمرهٔ کل', inp('', '۲۰'))}</div>
    <div class="col gap-s"><span class="lbl">نوع تحویل</span>${segc([['f', 'فایل'], ['t', 'متن'], ['l', 'لینک'], ['m', 'ترکیبی']], ui('stype', 'm'), 'stype')}</div>
    <label class="row between sm m6" style="cursor:pointer">تحویل با تأخیر مجاز است ${sw(true)}</label>
    <label class="row between sm m6" style="cursor:pointer">روبریک نگارش (محتوا، سازمان‌دهی، زبان) ${sw(true)}</label>
    <div class="row gap-s" style="margin-top:auto"><button type="button" class="btn sec grow">ذخیرهٔ پیش‌نویس</button><button type="button" class="btn pri grow" ${setA('new=')}>انتشار</button></div></div></div>` : '';
  return dash('teacher', 'assignments', `
    ${classHead('assignments')}
    <div class="row between wrap-r gap-s"><h2 class="h2">تکالیف</h2><button type="button" class="btn pri" ${setA('new=1')}>${ic('plus', 's')}تکلیف تازه</button></div>
    ${tbl(['عنوان', 'مهلت', 'نمرهٔ کل', 'تحویل‌شده', 'منتظر تصحیح', 'وضعیت', ''], [
      [`<b class="lat ltr">Writing · My last holiday</b>`, 'امروز ۲۳:۵۹', '۲۰', `<span class="row gap-s" style="min-width:120px">${bar(75)}<span class="xs num">۶/۸</span></span>`, pill('۵', 'warn'), pill('منتشرشده', 'ok'), `<a class="btn pri xs" ${go('grade')}>تصحیح</a>`],
      [`<b class="lat ltr">Listening · Unit 7 worksheet</b>`, '۲۷ مهر', '۱۰', `<span class="row gap-s" style="min-width:120px">${bar(25)}<span class="xs num">۲/۸</span></span>`, pill('۰'), pill('منتشرشده', 'ok'), `<button type="button" class="btn ghost xs">ویرایش</button>`],
      [`<b class="lat ltr">Writing · Plan your dream trip</b>`, '۲۸ مهر', '۲۰', '<span class="xs mut">—</span>', '<span class="xs mut">—</span>', pill('پیش‌نویس'), `<button type="button" class="btn ghost xs" ${setA('new=1')}>ویرایش</button>`],
      [`<b class="lat ltr">Grammar · Unit 1 exercises</b>`, '۷ مهر', '۱۰', `<span class="row gap-s" style="min-width:120px">${bar(100)}<span class="xs num">۸/۸</span></span>`, pill('۰'), pill('بسته', 'out'), `<button type="button" class="btn ghost xs">نتایج</button>`]
    ], { wf: 'Assignments · progress bars' })}`, { mtitle: 'تکالیف', back: 'dash-teacher', over: drawer });
});

page('grade', {
  g: 'Teacher', en: 'Grade submission', fa: 'تصحیح تکلیف', path: '/dashboard/classes/[classId]/assignments/[assignmentId]/grade', role: 'teacher',
  n: { goal: 'Grade a stack of submissions fast and consistently.', pts: ['Desktop: student list · submission · rubric panel. Tablet: student switcher on top. Phone: stacked, with a sticky “Save & next”.', 'Rubric (content, organisation, language) adds up to the score automatically; feedback stays with the score.', 'Late submissions are tagged.'], add: [] }
}, () => {
  const sc = [+ui('r1', '4'), +ui('r2', '3'), +ui('r3', '4')];
  const total = Math.round((sc[0] + sc[1] + sc[2]) / 15 * 20);
  const crit = [['محتوا', 'r1'], ['سازمان‌دهی', 'r2'], ['زبان', 'r3']];
  return dash('teacher', 'assignments', `
    ${head('Writing · My last holiday', 'B1-پاییز-۰۲ · ۶ تحویل از ۸ · ۵ منتظر تصحیح', `<button type="button" class="btn sec sm">${ic('download', 's')}دانلود همه</button>`, { crumbs: [['B1-پاییز-۰۲', 'modules'], ['تکالیف', 'assignments'], ['تصحیح']] })}
    <div class="t-only" style="max-width:420px">${fld('زبان‌آموز', sel(['سارا کریمی · منتظر', 'نیما احمدی · منتظر', 'مهسا رضایی · تصحیح‌شده']))}</div>
    <div style="display:grid;grid-template-columns:var(--gcols);gap:20px;align-items:start" class="gradegrid">
      <aside class="card s col gap-xs d-only" data-wf="Submission list"><b class="sm" style="padding:4px 6px 8px">تحویل‌ها</b>${[['سارا کریمی', 'منتظر', 1], ['نیما احمدی', 'منتظر', 0], ['آرش محمدی', 'با تأخیر', 0], ['الهام شریفی', 'منتظر', 0], ['ترانه موسوی', 'منتظر', 0], ['مهسا رضایی', '۱۸', 0], ['کیان صادقی', 'تحویل نشده', 0], ['پارسا نوری', 'تحویل نشده', 0]].map(([n, s, a]) => `<button type="button" class="row gap-s" style="padding:8px;border-radius:10px;${a ? 'background:var(--teal-1)' : ''}">${av(n, 's')}<span class="sm m6 grow">${n}</span>${s === 'منتظر' ? pill(s, 'warn') : s === 'با تأخیر' ? pill(s, 'bad') : s === 'تحویل نشده' ? pill('—', 'out') : pill(s, 'ok')}</button>`).join('')}</aside>
      <article class="card col gap-m" style="min-width:0" data-wf="Submission">
        <div class="row gap-s">${av('سارا کریمی')}<div class="col grow" style="gap:0"><b>سارا کریمی</b><span class="xs mut">ارسال: دیروز ۲۱:۴۰ · ۱۴۲ کلمه</span></div>${pill('به‌موقع', 'ok')}</div>
        <div class="prose lat ltr" style="text-align:left;font-size:16px;line-height:1.9;max-width:none"><p>Last summer I travelled to Istanbul with my sister. Our flight had a layover in Doha, so our itinerary was very long. When we arrived, we checked in to a small hotel near Taksim.</p><p>The best day was when we took a boat on the Bosphorus. We <span style="background:var(--warn-1);border-bottom:2px solid var(--warn)">have seen</span> many beautiful buildings and ate fresh fish. I was very tired because of the jet lag, but it was worth it.</p></div>
        <div class="row gap-s well">${ic('clip', 's')}<span class="sm grow ltr">istanbul-trip.docx</span><span class="xs mut">۴۸ کیلوبایت</span><button type="button" class="btn ghost xs">${ic('download', 's')}</button></div>
      </article>
      <aside class="card col gap-m sticky" data-wf="Rubric + feedback">
        <div class="row between"><b class="h3">روبریک نگارش</b><b class="h2 num">${fa(total)} <small class="sm mut">از ۲۰</small></b></div>
        ${crit.map(([t, k], i) => `<div class="col gap-xs"><div class="row between sm"><b>${t}</b><span class="num mut">${fa(sc[i])} از ۵</span></div><div class="seg" style="width:100%">${[1, 2, 3, 4, 5].map(v => `<button type="button" class="grow${sc[i] === v ? ' on' : ''}" style="justify-content:center" ${setA(k + '=' + v)}>${fa(v)}</button>`).join('')}</div></div>`).join('')}
        ${fld('بازخورد', area('', 'Great use of Unit 7 words! Watch the tense: “we saw”, not “we have seen”, for a finished trip.', 4))}
        <div class="row gap-s"><button type="button" class="btn sec grow">ذخیره</button><button type="button" class="btn pri grow">ثبت و بعدی${ic('arrowL', 's')}</button></div>
      </aside>
    </div>`, { mtitle: 'تصحیح', back: 'assignments' });
});

page('quizzes', {
  g: 'Teacher', en: 'Quizzes', fa: 'آزمون‌های کلاس', path: '/dashboard/classes/[classId]/quizzes', role: 'teacher',
  n: { goal: 'Build auto-graded quizzes, reuse bank questions, publish and read results.', pts: ['List with status and average on the start side, builder on the other; on phones the builder opens below the list.', 'MCQ and true/false with the correct answer marked; “Add from question bank” filters by the class level.'], add: [] }
}, () => dash('teacher', 'quizzes', `
  ${classHead('quizzes')}
  <div class="split rev t-stack" style="--aside:320px">
    <aside class="col gap-s" data-wf="Quiz list">${[['Unit 1 check', 'منتشرشده', 'میانگین ۸۵٪ · ۸ از ۸', 'ok', 0], ['Unit 2 check', 'منتشرشده', 'باز تا ۳۰ مهر · ۳ از ۸', 'ok', 0], ['Unit 7 check', 'پیش‌نویس', '۸ سؤال', '', 1]].map(([t, s, m, tone, a]) => `<button type="button" class="card s col gap-xs" style="text-align:start;${a ? 'border-color:var(--teal);box-shadow:0 0 0 1px var(--teal) inset' : ''}"><span class="row between"><b class="lat ltr">${t}</b>${pill(s, tone)}</span><span class="xs mut">${m}</span></button>`).join('')}<button type="button" class="btn sec block">${ic('plus', 's')}آزمون تازه</button></aside>
    <section class="card col gap-l" data-wf="Builder · MCQ / TF, bank import, publish">
      <div class="row between wrap-r gap-s"><div class="col" style="gap:0"><b class="h2 lat ltr" style="text-align:right">Unit 7 check</b><span class="xs mut">پیش‌نویس · تصحیح خودکار</span></div><div class="row gap-s"><button type="button" class="btn sec sm">${ic('layers', 's')}افزودن از بانک سؤال</button><button type="button" class="btn pri sm">انتشار</button></div></div>
      ${[['چندگزینه‌ای', 'Before your flight, you need to ___ at the desk.', ['check in', 'check out', 'look up', 'take off'], 0], ['درست / نادرست', 'A layover is a stop between two flights.', ['درست', 'نادرست'], 0], ['چندگزینه‌ای', 'Have your ___ ready at the gate.', ['itinerary', 'boarding pass', 'jet lag', 'luggage'], 1]].map(([k, q, opts, c], i) => `<div class="col gap-s" style="padding:16px;border:1px solid var(--line-2);border-radius:14px"><div class="row between"><span class="xs mut">سؤال ${fa(i + 1)} · ${k}</span><span class="row gap-xs"><button type="button" class="btn ghost xs ic" aria-label="ویرایش">${ic('edit', 's')}</button><button type="button" class="btn ghost xs ic" aria-label="حذف">${ic('trash', 's')}</button></span></div><p class="lat ltr" style="text-align:left;font-size:16px">${q}</p><div class="row wrap-r gap-s">${opts.map((o, j) => `<span class="pill ${j === c ? 'ok' : 'out'}" style="height:30px;font-size:13px">${j === c ? ic('check', 's') : ''}<span class="${/[a-z]/i.test(o) ? 'lat ltr' : ''}">${o}</span></span>`).join('')}</div></div>`).join('')}
      <button type="button" class="btn soft">${ic('plus', 's')}سؤال تازه</button>
    </section>
  </div>`, { mtitle: 'آزمون‌ها', back: 'dash-teacher' }));

page('gradebook', {
  g: 'Teacher', en: 'Gradebook', fa: 'دفتر نمره', path: '/dashboard/classes/[classId]/gradebook', role: 'teacher',
  n: { goal: 'See every student’s composite grade and who is at risk before it is too late.', pts: ['Weights are visible and editable per class (attendance 20 · homework 40 · quizzes 40 by default).', 'Final grade bold; below-threshold students flagged; certificate eligibility as a pill.', 'CSV export for staff/director; phones get one card per student.'], add: [] }
}, () => dash('teacher', 'gradebook', `
  ${classHead('gradebook')}
  <div class="row between wrap-r gap-m"><div class="row wrap-r gap-s" data-wf="Weights">${[['حضور', '۲۰٪'], ['تکالیف', '۴۰٪'], ['آزمون‌ها', '۴۰٪']].map(([a, b]) => `<span class="pill navy" style="height:30px;font-size:13px">${a} <b>${b}</b></span>`).join('')}<button type="button" class="lnk sm">ویرایش وزن‌ها</button></div><button type="button" class="btn sec sm">${ic('download', 's')}خروجی CSV</button></div>
  ${tbl(['زبان‌آموز', { h: 'حضور', e: 1 }, { h: 'تکالیف', e: 1 }, { h: 'آزمون‌ها', e: 1 }, { h: 'نمرهٔ نهایی', e: 1 }, 'گواهی'], [
    ['سارا کریمی', 100, 92, 90], ['مهسا رضایی', 96, 88, 85], ['نیما احمدی', 92, 78, 85], ['الهام شریفی', 92, 80, 76], ['ترانه موسوی', 88, 74, 80], ['آرش محمدی', 84, 70, 72], ['پارسا نوری', 72, 61, 68], ['کیان صادقی', 64, 55, 60]
  ].map(([n, a, h, q]) => { const f = Math.round(a * .2 + h * .4 + q * .4); return [`<span class="row gap-s">${av(n, 's')}<b class="sm">${n}</b></span>`, `<span class="num">${pct(a)}</span>`, `<span class="num">${pct(h)}</span>`, `<span class="num">${pct(q)}</span>`, `<b class="num" style="color:${f < 70 ? 'var(--bad)' : 'var(--ink)'}">${pct(f)}</b>`, f >= 70 && a >= 80 ? pill('واجد شرایط', 'ok') : pill(f < 70 ? 'در خطر' : 'حضور کم', 'bad')]; }), { wf: 'Gradebook · composite, risk flags' })}
  <p class="xs mut">حد نصاب گواهی پایان دوره: حضور ۸۰٪ و نمرهٔ نهایی ۷۰٪ (از تنظیمات مؤسسه).</p>`, { mtitle: 'دفتر نمره', back: 'dash-teacher' }));

page('attendance', {
  g: 'Teacher', en: 'Take attendance', fa: 'ثبت حضور و غیاب', path: '/dashboard/attendance/[occurrenceId]', role: 'teacher',
  n: { goal: 'Confirm attendance for one session in seconds, using the live-class suggestion.', pts: ['Each row shows minutes online as a bar plus the system suggestion; one tap confirms all suggestions.', 'Four-state segmented control (present, late, absent, excused) with an optional note.', 'Manual entries are never overwritten by suggestions, as in the current rules.'], add: [] }
}, () => {
  const rows = [['سارا کریمی', 90, 'p'], ['نیما احمدی', 88, 'p'], ['مهسا رضایی', 86, 'p'], ['آرش محمدی', 84, 'p'], ['الهام شریفی', 90, 'p'], ['ترانه موسوی', 71, 'p'], ['کیان صادقی', 18, 'l'], ['پارسا نوری', 0, 'a']];
  const lab = { p: 'حاضر', l: 'تأخیر', a: 'غایب', e: 'موجه' };
  return dash('teacher', 'attendance', `
    ${head('حضور و غیاب · جلسهٔ ۷', 'B1-پاییز-۰۲ · شنبه ۲۵ مهر · ۱۸:۰۰ تا ۱۹:۳۰', '', { crumbs: [['تقویم', 'calendar'], ['جلسهٔ ۷']] })}
    <div class="note row wrap-r" data-wf="Suggestion from live class">${ic('sparkle')}<span class="sm grow" style="min-width:220px">پیشنهاد از کلاس آنلاین: <b>۶ حاضر، ۱ با تأخیر، ۱ غایب</b>. ملاک: حضور حداقل ۲۵٪ جلسه یا ۵ دقیقه.</span><button type="button" class="btn pri sm" ${setA(rows.map((r, i) => 'at' + i + '=' + r[2]).join(';'))}>پذیرش همهٔ پیشنهادها</button></div>
    <div class="card col" style="padding:6px 18px" data-wf="Student rows · minutes online, suggestion, 4-state control">${rows.map(([n, m, s], i) => { const cur = ui('at' + i, ''); return `<div class="row wrap-r gap-m" style="padding:14px 0;border-bottom:1px solid var(--line-2)"><span class="row gap-s" style="min-width:150px;flex:1">${av(n, 's')}<b class="sm">${n}</b></span><span class="col gap-xs" style="min-width:160px;flex:1"><span class="row gap-s">${bar(m / 90 * 100, m < 23 ? 'warn' : '')}<span class="xs num mut" style="white-space:nowrap">${fa(m)} از ۹۰ دقیقه</span></span><span class="xs faint">پیشنهاد: ${lab[s]}</span></span>${segc(Object.entries(lab), cur, 'at' + i)}<button type="button" class="btn ghost sm ic" aria-label="یادداشت">${ic('note', 's')}</button></div>`; }).join('')}</div>
    <div class="row between wrap-r gap-s"><span class="sm mut">${fa(rows.filter((r, i) => ui('at' + i, '')).length)} از ۸ ثبت شده</span><div class="row gap-s"><a class="btn sec" ${go('calendar')}>انصراف</a><button type="button" class="btn pri" ${setA('saved2=1')}>ذخیرهٔ حضور و غیاب</button></div></div>
    ${ui('saved2') === '1' ? toast('حضور و غیاب جلسهٔ ۷ ذخیره شد.') : ''}`, { mtitle: 'حضور و غیاب', back: 'calendar' });
});

page('attendance-report', {
  g: 'Teacher', en: 'Attendance report', fa: 'گزارش حضور', path: '/dashboard/classes/[classId]/attendance-report', role: 'teacher',
  n: { goal: 'Spot attendance patterns across sessions and export them.', pts: ['Matrix of students × sessions with a letter in every cell (colour is never the only cue).', 'Date range + CSV export; the matrix scrolls sideways inside its card on phones.'], add: [] }
}, () => {
  const S = ['p', 'p', 'p', 'l', 'p', 'p', 'p'];
  const data = [['سارا کریمی', 'ppppppp'], ['مهسا رضایی', 'pppppep'], ['نیما احمدی', 'pplpppp'], ['الهام شریفی', 'ppppapp'], ['ترانه موسوی', 'plppppp'], ['آرش محمدی', 'ppalppp'], ['پارسا نوری', 'papalpa'], ['کیان صادقی', 'apalpal']];
  const cell = { p: ['ح', 'var(--ok-1)', 'var(--ok)'], l: ['ت', 'var(--warn-1)', 'var(--warn)'], a: ['غ', 'var(--bad-1)', 'var(--bad)'], e: ['م', 'var(--navy-1)', 'var(--navy)'] };
  return dash('teacher', 'attendance-report', `
    ${classHead('attendance-report')}
    <div class="row between wrap-r gap-s"><div class="row wrap-r gap-s">${fld('از', `<input class="inp" style="height:40px;width:150px" value="۱ مهر ۱۴۰۵">`)}${fld('تا', `<input class="inp" style="height:40px;width:150px" value="۲۵ مهر ۱۴۰۵">`)}</div><button type="button" class="btn sec sm">${ic('download', 's')}خروجی CSV</button></div>
    ${tbl(['زبان‌آموز', ...Array.from({ length: 7 }, (_, i) => `ج${fa(i + 1)}`), { h: 'حضور', e: 1 }], data.map(([n, s]) => [`<span class="row gap-s" style="white-space:nowrap">${av(n, 's')}<b class="sm">${n}</b></span>`, ...s.split('').map(k => `<span style="display:inline-grid;place-items:center;width:30px;height:30px;border-radius:8px;background:${cell[k][1]};color:${cell[k][2]};font-weight:700;font-size:13px">${cell[k][0]}</span>`), `<b class="num">${pct(Math.round(s.split('').filter(k => k === 'p' || k === 'e').length / 7 * 100))}</b>`]), { scroll: 640, wf: 'Students × sessions matrix · letters + colour' })}
    <div class="row wrap-r gap-l xs mut">${Object.entries(cell).map(([k, [l, bg, fg]]) => `<span class="row gap-xs"><span style="display:inline-grid;place-items:center;width:22px;height:22px;border-radius:6px;background:${bg};color:${fg};font-weight:700">${l}</span>${{ p: 'حاضر', l: 'با تأخیر', a: 'غایب', e: 'غیبت موجه' }[k]}</span>`).join('')}</div>`, { mtitle: 'گزارش حضور', back: 'dash-teacher' });
});

page('question-bank', {
  g: 'Teacher', en: 'Question bank', fa: 'بانک سؤال', path: '/dashboard/question-bank', role: 'any', defRole: 'teacher',
  n: { goal: 'Keep reusable questions tagged by CEFR level and type.', pts: ['Level and type filters with counts; each question shows its correct answer and how many quizzes use it.', 'Edit opens a drawer with stem, options (radio for the correct one) and level.'], add: [] }
}, ctx => {
  const lv = ui('qbl', 'B1'); const ed = ui('qe') === '1';
  const drawer = ed ? `<div class="ov"><div class="scrim" ${setA('qe=')}></div><div class="drawer" data-wf="Question editor"><div class="row between"><b class="h2">ویرایش سؤال</b><button type="button" class="btn ghost ic" ${setA('qe=')} aria-label="بستن">${ic('x')}</button></div><div class="fgrid">${fld('نوع', sel(['چندگزینه‌ای', 'درست / نادرست']))}${fld('سطح', sel(['A1', 'A2', 'B1', 'B2', 'C1'], 'B1'))}</div>${fld('صورت سؤال', `<textarea class="inp ltr lat" rows="3">If I ___ more time, I would learn another language.</textarea>`)}<div class="col gap-s"><span class="lbl">گزینه‌ها (درست را انتخاب کنید)</span>${['have', 'had', 'will have', 'would have'].map((o, i) => `<label class="row gap-s"><input type="radio" name="c" ${i === 1 ? 'checked' : ''} style="accent-color:var(--teal);width:18px;height:18px"><input class="inp ltr lat" value="${o}"></label>`).join('')}</div>${fld('برچسب‌ها', inp('', 'second conditional, grammar'), '', true)}<div class="row gap-s" style="margin-top:auto"><button type="button" class="btn sec grow" ${setA('qe=')}>انصراف</button><button type="button" class="btn pri grow" ${setA('qe=')}>ذخیره</button></div></div></div>` : '';
  return dash(ctx.role, 'question-bank', `
    ${head('بانک سؤال', 'سؤال‌های مشترک آموزشگاه برای آزمون‌ها و تعیین سطح', `<button type="button" class="btn pri" ${setA('qe=1')}>${ic('plus', 's')}سؤال تازه</button>`)}
    <div class="toolbar">${search('جستجو در صورت سؤال یا برچسب')}${chips([['A1', 'A1', 42], ['A2', 'A2', 38], ['B1', 'B1', 51], ['B2', 'B2', 27], ['C1', 'C1', 9]], lv, 'qbl', 'scroll')}</div>
    <div class="col gap-s" data-wf="Question cards · level, type, answer, usage">${[['If I ___ more time, I would learn another language.', ['have', 'had', 'will have'], 1, 'چندگزینه‌ای', 4], ['She has been working here ___ 2022.', ['for', 'since', 'from'], 1, 'چندگزینه‌ای', 2], ['“Itinerary” means the full plan of a trip.', ['True', 'False'], 0, 'درست / نادرست', 1], ['The report ___ by the manager yesterday.', ['wrote', 'was written', 'has written'], 1, 'چندگزینه‌ای', 3]].map(([q, o, c, k, u]) => `<div class="card s row top gap-m wrap-r"><div class="col gap-s grow" style="min-width:240px"><span class="row gap-s">${lvl(lv)}<span class="xs mut">${k} · در ${fa(u)} آزمون</span></span><p class="lat ltr" style="text-align:left">${q}</p><div class="row wrap-r gap-xs">${o.map((x, j) => `<span class="pill ${j === c ? 'ok' : 'out'} lat">${j === c ? ic('check', 's') : ''}${x}</span>`).join('')}</div></div><button type="button" class="btn ghost sm" ${setA('qe=1')}>${ic('edit', 's')}ویرایش</button></div>`).join('')}</div>`, { mtitle: 'بانک سؤال', over: drawer });
});

page('grammar-admin', {
  g: 'Teacher', en: 'Grammar editor', fa: 'ویرایش درس گرامر', path: '/dashboard/grammar', role: 'any', defRole: 'teacher',
  n: { goal: 'Write, preview and publish grammar lessons.', pts: ['Lesson list beside a Markdown editor with Write/Preview toggle; on phones the editor replaces the list.', 'Slug, level, PDF and publish state live above the editor, not in a separate screen.'], add: [] }
}, ctx => {
  const m = ui('gm', 'w');
  return dash(ctx.role, 'grammar-admin', `
    ${head('درس‌های گرامر', '۹ درس منتشرشده · ۲ پیش‌نویس', `<button type="button" class="btn pri">${ic('plus', 's')}درس تازه</button>`)}
    <div class="split rev" style="--aside:300px;--aside-t:240px">
      <aside class="card s col gap-xs dt-only" data-wf="Lesson list">${[['Present perfect continuous', 'B1', 1, 1], ['Conditionals 0–3', 'B1', 1, 0], ['Reported speech', 'B2', 1, 0], ['Phrasal verbs for travel', 'B1', 0, 0], ['Articles: a, an, the', 'A1', 1, 0]].map(([t, l, p, a]) => `<button type="button" class="row gap-s" style="padding:10px;border-radius:10px;text-align:start;${a ? 'background:var(--teal-1)' : ''}">${lvl(l)}<span class="sm m6 grow lat ltr" style="text-align:right">${t}</span>${p ? '' : pill('پیش‌نویس')}</button>`).join('')}</aside>
      <section class="card col gap-m" data-wf="Editor · Markdown with preview">
        <div class="fgrid" style="--c:3">${fld('عنوان', inp('', 'Present perfect continuous', 'text', 'ltr lat'))}${fld('نامک (slug)', inp('', 'present-perfect-continuous', 'text', 'ltr'))}${fld('سطح', sel(['A1', 'A2', 'B1', 'B2', 'C1'], 'B1'))}</div>
        <div class="row between wrap-r gap-s">${segc([['w', 'ویرایش'], ['p', 'پیش‌نمایش']], m, 'gm')}<div class="row gap-xs">${['type', 'list', 'link', 'image'].map(i => `<button type="button" class="btn ghost sm ic" aria-label="${i}">${ic(i, 's')}</button>`).join('')}</div></div>
        ${m === 'w' ? `<textarea class="inp ltr" rows="12" style="font-family:'IBM Plex Mono',monospace;font-size:13.5px;line-height:1.8">## When do we use it?\nFor an action that **started in the past** and is still going on.\n\n> Subject + have/has been + verb-ing\n\n- I have been learning English **for** three years.\n- She has been working here **since** 2022.</textarea>` : `<div class="well prose" style="max-width:none"><b class="h3">کِی استفاده می‌کنیم؟</b><p>برای کاری که در گذشته شروع شده و هنوز ادامه دارد.</p><p class="lat ltr" style="text-align:left">I have been learning English <b>for</b> three years.</p></div>`}
        <div class="row wrap-r gap-m"><button type="button" class="btn sec sm">${ic('upload', 's')}PDF درس</button><span class="xs mut">present-perfect-continuous.pdf · ۳۲۰ کیلوبایت</span><span class="ms-auto row gap-s sm m6">منتشرشده ${sw(true, 'انتشار')}</span></div>
        <div class="row gap-s"><button type="button" class="btn pri">ذخیره</button><a class="btn ghost" ${go('grammar-article')}>${ic('ext', 's')}دیدن در سایت</a></div>
      </section>
    </div>`, { mtitle: 'گرامر' });
});

page('library-admin', {
  g: 'Teacher', en: 'Library manager', fa: 'مدیریت کتابخانه', path: '/dashboard/library', role: 'any', defRole: 'staff',
  n: { goal: 'Upload class media and control which classes can open it.', pts: ['Drop zone first; table shows type, size, linked classes as chips and uploader.', 'Access stays class-scoped (only members of linked classes can download), which the table makes visible.'], add: [] }
}, ctx => dash(ctx.role, 'library-admin', `
  ${head('کتابخانه', 'فایل‌ها فقط برای اعضای کلاس‌های پیوندشده قابل دانلودند.')}
  <div class="drop" data-wf="Upload drop zone">${ic('upload', 'l')}<b>فایل‌ها را اینجا رها کنید</b><span class="xs mut">PDF، صوت، ویدیو، سند و کاربرگ</span><button type="button" class="btn pri sm">انتخاب فایل</button></div>
  <div class="toolbar">${search('جستجوی فایل')}${chips([['all', 'همه'], ['audio', 'صوت'], ['pdf', 'PDF'], ['video', 'ویدیو']], ui('lf', 'all'), 'lf', 'scroll')}</div>
  ${tbl(['فایل', 'نوع', 'حجم', 'کلاس‌ها', 'بارگذاری', ''], [
    [`<span class="row gap-s"><span class="ico" style="width:32px;height:32px;border-radius:8px">${ic('audio', 's')}</span><b class="sm lat ltr">Unit 7 · At the airport.mp3</b></span>`, 'صوت', '۳٫۹ مگابایت', `<span class="row wrap-r gap-xs">${pill('B1-پاییز-۰۲', 'navy')}${pill('B1-پاییز-۰۴', 'navy')}</span>`, '<span class="xs mut">مریم صالحی · ۲۰ مهر</span>', `<button type="button" class="btn ghost xs">${ic('link', 's')}پیوند</button>`],
    [`<span class="row gap-s"><span class="ico navy" style="width:32px;height:32px;border-radius:8px">${ic('file', 's')}</span><b class="sm lat ltr">Workbook · Units 1–4.pdf</b></span>`, 'PDF', '۲٫۴ مگابایت', pill('B1-پاییز-۰۲', 'navy'), '<span class="xs mut">لیلا مرادی · ۲ مهر</span>', `<button type="button" class="btn ghost xs">${ic('link', 's')}پیوند</button>`],
    [`<span class="row gap-s"><span class="ico navy" style="width:32px;height:32px;border-radius:8px">${ic('play', 's')}</span><b class="sm lat ltr">Pronunciation · schwa.mp4</b></span>`, 'ویدیو', '۴۸ مگابایت', `<span class="xs mut">بدون کلاس</span>`, '<span class="xs mut">سپیده فرهمند · ۱۱ شهریور</span>', `<button type="button" class="btn ghost xs">${ic('link', 's')}پیوند</button>`]
  ], { wf: 'Files · linked classes visible' })}`, { mtitle: 'کتابخانه' }));
