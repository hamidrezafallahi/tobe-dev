/* p-staff.js — staff, director and developer pages */

const S_ROLE = () => (V.role === 'director' ? 'director' : 'staff');

page('dash-staff', {
  g: 'Staff & Director', en: 'Staff overview', fa: 'نمای کلی کارمند', path: '/dashboard', role: 'staff',
  n: { goal: 'Start the front-desk day: what needs a call, a payment or an enrollment.', pts: ['Four KPIs that each link to their queue (enrollments, classes, placement requests, overdue).', 'Quick actions for the four most common jobs.', 'Today’s sessions with live state, and new placement requests with a call button.', 'Sidebar groups by job: Operations, Money, Teaching, Public site, Tools.'], add: [] }
}, () => dash('staff', 'dash-staff', `
  ${greet('لیلا', 'امروز ۵ درخواست تعیین سطح تازه و ۱۲ فاکتور معوق منتظر شماست.')}
  <div class="g" style="--c:4;--ct:2;--cm:2" data-wf="KPIs · each links to its queue">${kpi('ثبت‌نام فعال', '۱۸۶', '+۱۲ در این هفته', 'users', '', 'up')}${kpi('کلاس‌های باز', '۲۴', 'میانگین پرشدن ۸۷٪', 'grid', 'navy')}${kpi('درخواست تعیین سطح', '۵ <small>جدید</small>', 'قدیمی‌ترین: ۳ ساعت پیش', 'phone', 'warn')}${kpi('فاکتور معوق', '۱۲', '۲۱۶ میلیون ریال', 'alert', 'bad', 'dn')}</div>
  <div class="row wrap-r gap-s" data-wf="Quick actions"><a class="btn pri" ${go('enrollments')}>${ic('plus', 's')}ثبت‌نام زبان‌آموز</a><a class="btn sec" ${go('users')}>${ic('user', 's')}کاربر تازه</a><a class="btn sec" ${go('debtors')}>${ic('card', 's')}ثبت پرداخت</a><a class="btn sec" ${go('classes')}>${ic('grid', 's')}کلاس تازه</a></div>
  <div class="split t-stack" style="--aside:420px">
    <section class="col gap-m" data-wf="Today’s sessions"><div class="row between"><h2 class="h2">جلسات امروز</h2><a class="lnk sm" ${go('calendar')}>تقویم</a></div>
      ${tbl(['ساعت', 'کلاس', 'استاد', 'وضعیت', { h: 'آنلاین', e: 1 }], [['۱۰:۰۰', 'A1-پاییز-۰۳', 'نگار امینی', pill('برگزار شد', 'out'), '۹/۱۰'], ['۱۶:۰۰', 'SC-پاییز-۰۱', 'سپیده فرهمند', pill('برگزار شد', 'out'), '۶/۸'], ['۱۸:۰۰', 'B1-پاییز-۰۲', 'مریم صالحی', pill('زنده', 'live', true), '۶/۸'], ['۱۹:۰۰', 'IELTS-پاییز-۰۱', 'علی رضوانی', pill('برنامه‌ریزی‌شده', 'navy'), '—']].map(r => [`<b class="num">${r[0]}</b>`, ...r.slice(1)]))}</section>
    <section class="card col gap-m" data-wf="New placement requests · call"><div class="row between"><b class="h3">درخواست‌های تازهٔ تعیین سطح</b><a class="lnk sm" ${go('placement-requests')}>همه</a></div>
      ${[['یاسمن قاسمی', '۰۹۱۲۳۴۵۶۷۸۹', 'انگلیسی · نمی‌دانم', '۳ ساعت پیش'], ['بردیا اکبری', '۰۹۳۵۱۱۱۲۲۳۳', 'آیلتس · B2', '۵ ساعت پیش'], ['رها جعفری', '۰۹۱۹۸۷۶۵۴۳۲', 'آلمانی · A1', 'دیروز']].map(([n, p, w, t]) => `<div class="row gap-m">${av(n)}<div class="col grow" style="gap:0;min-width:0"><b class="sm">${n}</b><span class="xs mut">${w} · ${t}</span></div><span class="xs num ltr dt-only">${p}</span><button type="button" class="btn soft sm ic" aria-label="تماس با ${n}">${ic('phone', 's')}</button></div>`).join('')}</section>
  </div>
  <div class="g" style="--c:2;--ct:2;--cm:1">
    <section class="card col gap-m" data-wf="Classes almost full / waitlist"><b class="h3">کلاس‌های نزدیک به تکمیل</b>${[['B1-پاییز-۰۲', 8, 2], ['IELTS-پاییز-۰۱', 7, 3], ['KIDS-پاییز-۰۱', 5, 0]].map(([c, n, w]) => `<a class="row gap-m" ${go('enrollments')}><b class="sm" style="min-width:120px">${c}</b><div class="grow">${bar(n * (c.startsWith('I') ? 12.5 : c.startsWith('K') ? 16.6 : 10), 'warn')}</div><span class="xs num" style="white-space:nowrap">${fa(n)}/${c.startsWith('I') ? '۸' : c.startsWith('K') ? '۶' : '۱۰'}</span>${w ? pill(`${fa(w)} در انتظار`, 'navy') : ''}</a>`).join('')}</section>
    <section class="card col gap-m" data-wf="Top debtors"><div class="row between"><b class="h3">بیشترین معوقه</b><a class="lnk sm" ${go('debtors')}>همه</a></div>${[['کیان صادقی', 36000000, 21], ['پارسا نوری', 18000000, 9], ['امیر حسینی', 12000000, 4]].map(([n, a, d]) => `<div class="row gap-m">${av(n, 's')}<b class="sm grow">${n}</b><span class="num sm">${rial(a)}</span>${pill(`${fa(d)} روز`, d > 14 ? 'bad' : 'warn')}</div>`).join('')}</section>
  </div>`, { mtitle: 'نمای کلی' }));

page('director', {
  g: 'Staff & Director', en: 'Director view', fa: 'نمای مدیر', path: '/dashboard/director', role: 'director',
  n: { goal: 'Judge the term in one look: capacity fill, recorded attendance, collections and churn.', pts: ['Four metric cards with the formula in plain words (e.g. churn = dropped ÷ (active + dropped)).', 'Fill by class as a sorted bar chart; at-risk classes flagged in the table below.', 'Term picker at the top; links to revenue and debtors.'], add: [] }
}, () => dash('director', 'director', `
  ${head('نمای مدیر', 'ظرفیت، حضور، وصول و ریزش ترم را در یک نگاه ببینید.', `<label class="inpw"><span class="sr">ترم</span>${sel(['پاییز ۱۴۰۵', 'تابستان ۱۴۰۵', 'بهار ۱۴۰۵'])}</label><a class="btn sec" ${go('revenue')}>درآمد</a><a class="btn sec" ${go('debtors')}>بدهکاران</a>`)}
  <div class="g" style="--c:4;--ct:2;--cm:1" data-wf="Term metrics">
    <div class="kpi row gap-m" style="flex-direction:row;align-items:center">${ring(87, '۸۷٪')}<div class="col" style="gap:0"><span class="k-l">پرشدن ظرفیت</span><b class="num">۱۸۶ از ۲۱۴ صندلی</b><span class="k-d">۲۴ کلاس</span></div></div>
    <div class="kpi row gap-m" style="flex-direction:row;align-items:center">${ring(91, '۹۱٪', '', 'var(--navy)')}<div class="col" style="gap:0"><span class="k-l">حضور ثبت‌شده</span><b class="num">۴۱۲ از ۴۵۲ جلسه</b><span class="k-d">۴۰ جلسه بدون ثبت</span></div></div>
    <div class="kpi"><span class="k-l">وصول باقی‌مانده</span><span class="k-v num">۲۸٪</span>${bar(72)}<span class="k-d row between"><span>پرداخت‌شده ۷۲٪</span><span style="color:var(--bad)">معوقه ۹٪</span></span></div>
    <div class="kpi"><span class="k-l">ریزش</span><span class="k-v num">۴٫۶٪</span><span class="k-d">۹ انصراف ÷ (۱۸۶ فعال + ۹ انصراف)</span></div>
  </div>
  <div class="split t-stack" style="--aside:420px">
    <section class="card col gap-m" data-wf="Fill by class · sorted bars"><b class="h3">پرشدن به تفکیک کلاس</b>${[['B1-پاییز-۰۲', 80], ['A1-پاییز-۰۳', 90], ['IELTS-پاییز-۰۱', 88], ['A2-پاییز-۰۱', 70], ['B2-پاییز-۰۱', 40], ['DE-A1-پاییز-۰۱', 100], ['SC-پاییز-۰۱', 75]].sort((a, b) => b[1] - a[1]).map(([c, v]) => `<div class="row gap-m"><span class="sm" style="width:130px;white-space:nowrap">${c}</span><div class="grow">${bar(v, v < 50 ? 'bad' : v < 75 ? 'warn' : '')}</div><span class="xs num" style="width:36px">${pct(v)}</span></div>`).join('')}</section>
    <section class="card col gap-m" data-wf="At-risk list"><b class="h3">نیاز به توجه</b>${[['bad', 'B2-پاییز-۰۱', 'پرشدن ۴۰٪ · ۶ جای خالی'], ['warn', 'A2-پاییز-۰۱', 'حضور ۷۸٪ در سه جلسهٔ اخیر'], ['warn', 'SC-پاییز-۰۱', '۲ انصراف در این ماه']].map(([t, c, s]) => `<div class="row top gap-m"><span class="ico ${t}">${ic('alert', 's')}</span><div class="col" style="gap:0"><b class="sm">${c}</b><span class="xs mut">${s}</span></div></div>`).join('')}</section>
  </div>
  ${tbl(['کلاس', 'پرشدن', { h: 'حضور', e: 1 }, { h: 'مانده', e: 1 }, { h: 'انصراف', e: 1 }, ''], [['B1-پاییز-۰۲', '۸/۱۰', '۹۴٪', rial(18000000), '۰', ''], ['A2-پاییز-۰۱', '۷/۱۰', '۷۸٪', rial(34000000), '۱', pill('در خطر', 'bad')], ['B2-پاییز-۰۱', '۴/۱۰', '۹۰٪', '۰', '۰', pill('پرشدن کم', 'warn')], ['IELTS-پاییز-۰۱', '۷/۸', '۹۶٪', rial(52000000), '۰', '']].map(r => [`<b>${r[0]}</b>`, `<span class="num">${r[1]}</span>`, `<span class="num">${r[2]}</span>`, `<span class="num">${r[3]}</span>`, `<span class="num">${r[4]}</span>`, r[5]]), { wf: 'Class table · flags' })}`, { mtitle: 'نمای مدیر' }));

page('users', {
  g: 'Staff & Director', en: 'Users', fa: 'کاربران', path: '/dashboard/users', role: 'staff',
  n: { goal: 'Create, find, edit and deactivate accounts for every role.', pts: ['Role tabs with counts, search and status filter; table becomes cards on phones.', 'Create drawer requires a password (PRODUCT step 1) with a generator and a “must change on first login” switch.'], add: [] }
}, () => {
  const t = ui('rt', 'all'); const d = ui('nu') === '1';
  const drawer = d ? `<div class="ov"><div class="scrim" ${setA('nu=')}></div><div class="drawer" data-wf="Create user drawer"><div class="row between"><b class="h2">کاربر تازه</b><button type="button" class="btn ghost ic" ${setA('nu=')} aria-label="بستن">${ic('x')}</button></div>
    <div class="fgrid">${fld('نام', inp('', ''))}${fld('نام خانوادگی', inp('', ''))}${fld('ایمیل', inp('name@example.com', '', 'email', 'ltr'))}${fld('تلفن', inp('۰۹۱۲…', '', 'tel', 'ltr'))}</div>
    <div class="col gap-s"><span class="lbl">نقش</span>${segc([['s', 'زبان‌آموز'], ['t', 'استاد'], ['st', 'کارمند'], ['d', 'مدیر']], ui('nr', 's'), 'nr')}</div>
    <label class="fld"><span class="lbl">رمز اولیه</span><span class="inpw">${ic('key', 's')}<input class="inp ltr" value="Tobe-7x4K-q9"><button type="button" class="btn ghost sm end">ساخت رمز</button></span><span class="hint">حداقل ۸ کاراکتر. رمز را به زبان‌آموز بدهید.</span></label>
    <label class="row between sm m6">الزام به تغییر رمز در اولین ورود ${sw(true)}</label>
    <div class="row gap-s" style="margin-top:auto"><button type="button" class="btn sec grow" ${setA('nu=')}>انصراف</button><button type="button" class="btn pri grow" ${setA('nu=')}>ساخت کاربر</button></div></div></div>` : '';
  const rows = [['نیما احمدی', 'nima.ahmadi@example.com', 'زبان‌آموز', '۰۹۱۲۴۵۶۷۸۹۰', 1, 'امروز ۱۷:۵۸'], ['مریم صالحی', 'm.salehi@example.com', 'استاد', '۰۹۱۲۱۱۱۲۲۳۳', 1, 'امروز ۱۷:۴۰'], ['کیان صادقی', 'kian.s@example.com', 'زبان‌آموز', '۰۹۳۵۴۴۴۵۵۶۶', 1, '۳ روز پیش'], ['لیلا مرادی', 'l.moradi@example.com', 'کارمند', '۰۹۱۹۲۲۲۳۳۴۴', 1, 'امروز ۰۸:۱۰'], ['رها جعفری', 'raha.j@example.com', 'زبان‌آموز', '۰۹۱۹۸۷۶۵۴۳۲', 0, 'هرگز']];
  return dash(S_ROLE(), 'users', `
    ${head('کاربران', 'حساب‌های زبان‌آموز، استاد و کارمند', `<button type="button" class="btn pri" ${setA('nu=1')}>${ic('plus', 's')}کاربر تازه</button>`)}
    ${tabs([['all', 'همه', 246], ['s', 'زبان‌آموز', 214], ['t', 'استاد', 18], ['st', 'کارمند', 8], ['d', 'مدیر', 2]], t, 'rt')}
    <div class="toolbar">${search('نام، ایمیل یا تلفن')}${sel(['همهٔ وضعیت‌ها', 'فعال', 'غیرفعال', 'باید رمز را عوض کند'])}</div>
    ${tbl(['کاربر', 'نقش', 'تلفن', 'وضعیت', 'آخرین ورود', ''], rows.map(([n, e, r, p, a, l]) => [`<span class="row gap-s">${av(n, 's')}<span class="col" style="gap:0"><b class="sm">${n}</b><span class="xs mut ltr">${e}</span></span></span>`, pill(r, r === 'استاد' ? 'teal' : r === 'کارمند' ? 'navy' : ''), `<span class="num ltr">${p}</span>`, a ? pill('فعال', 'ok', true) : pill('باید رمز را عوض کند', 'warn'), `<span class="xs mut">${l}</span>`, `<span class="row gap-xs"><button type="button" class="btn ghost xs">ویرایش</button><button type="button" class="btn ghost xs" style="color:var(--bad)">غیرفعال</button></span>`]), { wf: 'Users table → cards on phones' })}
    <div class="row between sm mut"><span>۱ تا ۵ از ۲۴۶</span><span class="row gap-xs"><button type="button" class="btn sec sm ic" aria-label="قبلی">${ic('chevR', 's')}</button><button type="button" class="btn sec sm ic" aria-label="بعدی">${ic('chevL', 's')}</button></span></div>`, { mtitle: 'کاربران', over: drawer });
});

page('classes', {
  g: 'Staff & Director', en: 'Classes', fa: 'کلاس‌ها', path: '/dashboard/classes', role: 'staff',
  n: { goal: 'Find any class and see if it has room.', pts: ['Fill bar, waitlist and next session on every row; filters for term, level and teacher.', '“New class” can start from a catalog course so level and capacity are inherited.'], add: [] }
}, () => dash(S_ROLE(), 'classes', `
  ${head('کلاس‌ها', 'ترم پاییز ۱۴۰۵ · ۲۴ کلاس', `<button type="button" class="btn sec">${ic('layers', 's')}از روی دوره</button><button type="button" class="btn pri">${ic('plus', 's')}کلاس تازه</button>`)}
  <div class="toolbar">${search('کد کلاس یا نام دوره')}${sel(['پاییز ۱۴۰۵', 'تابستان ۱۴۰۵'])}${chips([['all', 'همه'], ['A', 'A'], ['B', 'B'], ['C', 'C']], ui('cl', 'all'), 'cl', 'scroll')}</div>
  ${tbl(['کلاس', 'استاد', 'زمان', 'ظرفیت', 'لیست انتظار', 'جلسهٔ بعد', ''], [['B1', 'B1-پاییز-۰۲', 'انگلیسی عمومی ۳', 'مریم صالحی', 'شنبه و دوشنبه ۱۸:۰۰', 8, 10, 2, 'امروز ۱۸:۰۰'], ['A1', 'A1-پاییز-۰۳', 'انگلیسی عمومی ۱', 'نگار امینی', 'یکشنبه و سه‌شنبه ۱۰:۰۰', 9, 10, 0, 'فردا ۱۰:۰۰'], ['B2+', 'IELTS-پاییز-۰۱', 'آمادگی آیلتس', 'علی رضوانی', 'یکشنبه و سه‌شنبه ۱۹:۰۰', 7, 8, 3, 'فردا ۱۹:۰۰'], ['B2', 'B2-پاییز-۰۱', 'انگلیسی عمومی ۴', 'کاوه نیک‌پور', 'سه‌شنبه و پنجشنبه ۱۵:۰۰', 4, 10, 0, 'سه‌شنبه ۱۵:۰۰']].map(([l, c, n, t, w, s, cap, wl, nx]) => [`<span class="row gap-s">${lvl(l)}<span class="col" style="gap:0"><b class="sm">${c}</b><span class="xs mut">${n}</span></span></span>`, t, `<span class="xs">${w}</span>`, `<span class="row gap-s" style="min-width:110px">${bar(s / cap * 100, s / cap < .5 ? 'bad' : s / cap > .85 ? 'warn' : '')}<span class="xs num">${fa(s)}/${fa(cap)}</span></span>`, wl ? pill(`${fa(wl)} نفر`, 'navy') : '<span class="xs mut">—</span>', `<span class="xs">${nx}</span>`, `<a class="btn sec xs" ${go('enrollments')}>ثبت‌نام‌ها</a>`]), { wf: 'Classes · fill + waitlist' })}`, { mtitle: 'کلاس‌ها' }));

page('enrollments', {
  g: 'Staff & Director', en: 'Class enrollments', fa: 'ثبت‌نام‌های کلاس', path: '/dashboard/classes/[classId]/enrollments', role: 'staff',
  n: { goal: 'Enroll, transfer and manage the waitlist for one class with full history.', pts: ['Status pills cover every state (pending payment, active, suspended, dropped, completed, transferred); only allowed transitions are offered.', 'Waitlist shows the 48-hour offer countdown.', 'Status history is a timeline beside the table (below it on phones).'], add: [] }
}, () => {
  const tb = ui('et', 'en');
  const st = { a: ['فعال', 'ok'], p: ['در انتظار پرداخت', 'warn'], s: ['تعلیق', 'navy'], d: ['انصراف', 'bad'], t: ['منتقل‌شده', 'out'] };
  return dash(S_ROLE(), 'classes', `
    ${classHead('enrollments', 'staff')}
    <div class="g" style="--c:4;--ct:4;--cm:2">${kpi('فعال', '۸', 'از ظرفیت ۱۰')}${kpi('در انتظار پرداخت', '۱', 'فعال‌سازی با پرداخت')}${kpi('لیست انتظار', '۲', '۱ پیشنهاد باز')}${kpi('انصراف و انتقال', '۲', 'در این ترم')}</div>
    ${tabs([['en', 'ثبت‌نام‌ها', 11], ['wl', 'لیست انتظار', 2]], tb, 'et')}
    <div class="split t-stack" style="--aside:320px">
      <div class="col gap-m">${tb === 'en' ? tbl(['زبان‌آموز', 'وضعیت', 'فاکتور', 'تاریخ ثبت‌نام', ''], [['سارا کریمی', 'a', pill('پرداخت‌شده', 'ok')], ['نیما احمدی', 'a', pill('پرداخت‌شده', 'ok')], ['آرش محمدی', 'a', pill('پرداخت جزئی', 'warn')], ['کیان صادقی', 'a', pill('معوق', 'bad')], ['یاسمن قاسمی', 'p', pill('صادرشده', 'navy')], ['بردیا اکبری', 'd', pill('سند بستانکار', 'out')], ['امیر حسینی', 't', '<span class="xs mut">→ B1-پاییز-۰۴</span>']].map(([n, s, inv]) => [`<span class="row gap-s">${av(n, 's')}<b class="sm">${n}</b></span>`, pill(st[s][0], st[s][1], s === 'a'), inv, '<span class="xs mut">۲ مهر ۱۴۰۵</span>', s === 'a' || s === 'p' ? `<span class="row gap-xs"><button type="button" class="btn ghost xs">تغییر وضعیت</button><button type="button" class="btn ghost xs">انتقال</button></span>` : '']), { wf: 'Enrollments · every status as a pill' })
      : `<div class="col gap-s" data-wf="Waitlist · 48h offers">${[['۱', 'رها جعفری', 'پیشنهاد داده شد · ۴۱ ساعت مانده', 'warn'], ['۲', 'امیر حسینی', 'در صف از ۱۸ مهر', '']].map(([p, n, s, tone]) => `<div class="card s row gap-m"><b class="lat" style="font-size:20px;color:var(--faint)">${p}</b>${av(n, 's')}<span class="col grow" style="gap:0"><b class="sm">${n}</b><span class="xs mut">${s}</span></span>${tone ? pill('پیشنهاد باز', 'warn') : `<button type="button" class="btn soft sm">ارسال پیشنهاد</button>`}</div>`).join('')}</div>`}</div>
      <aside class="card col gap-m sticky" data-wf="Status history · audit trail"><b class="h4">تاریخچهٔ وضعیت · آرش محمدی</b><ol class="col gap-m">${[['ok', 'فعال', 'با تسویهٔ قسط اول · لیلا مرادی', '۴ مهر ۱۰:۲۰'], ['warn', 'در انتظار پرداخت', 'ثبت‌نام توسط پذیرش', '۲ مهر ۱۶:۰۵']].map(([t, s, w, d]) => `<li class="row top gap-s"><span style="width:10px;height:10px;border-radius:50%;margin-top:7px;background:var(--${t})"></span><span class="col" style="gap:0"><b class="sm">${s}</b><span class="xs mut">${w}</span><span class="xs faint">${d}</span></span></li>`).join('')}</ol><div class="hr"></div><div class="row gap-s"><button type="button" class="btn sec sm grow">انتقال به کلاس دیگر</button><button type="button" class="btn sec sm grow">صدور فاکتور</button></div></aside>
    </div>`, { mtitle: 'ثبت‌نام‌ها', back: 'classes' });
});

page('terms', {
  g: 'Staff & Director', en: 'Terms', fa: 'ترم‌ها', path: '/dashboard/terms', role: 'staff',
  n: { goal: 'Open and close terms safely.', pts: ['Each term card shows dates, classes and enrollments with its open/closed state.', 'Closing explains every effect before confirming (stops enrollment, transfers and waitlist; hides classes publicly; keeps data; can reopen).'], add: [] }
}, () => {
  const c = ui('close') === '1';
  const modal = c ? `<div class="ov" role="dialog" aria-label="بستن ترم"><div class="scrim" ${setA('close=')}></div><div class="modal" data-wf="Close-term confirmation · consequences listed"><b class="h2">بستن ترم پاییز ۱۴۰۵؟</b><ul class="col gap-s sm">${['ثبت‌نام تازه، انتقال و لیست انتظار برای کلاس‌های این ترم متوقف می‌شود.', 'کلاس‌های این ترم از سایت عمومی برداشته می‌شوند.', 'هیچ داده‌ای پاک نمی‌شود و می‌توانید ترم را دوباره باز کنید.'].map(x => `<li class="row top gap-s">${ic('info', 's')}${x}</li>`).join('')}</ul><div class="row gap-s"><button type="button" class="btn sec grow" ${setA('close=')}>انصراف</button><button type="button" class="btn bad grow" ${setA('close=')}>بستن ترم</button></div></div></div>` : '';
  return dash(S_ROLE(), 'terms', `
    ${head('ترم‌ها', '', `<button type="button" class="btn pri">${ic('plus', 's')}ترم تازه</button>`)}
    <div class="g" style="--c:3;--ct:2;--cm:1" data-wf="Term cards">${[['پاییز ۱۴۰۵', 'FALL-1405', '۱ مهر تا ۳۰ آذر', 1, 24, 186], ['تابستان ۱۴۰۵', 'SUM-1405', '۱ تیر تا ۳۱ شهریور', 0, 21, 171], ['بهار ۱۴۰۵', 'SPR-1405', '۱ فروردین تا ۳۱ خرداد', 0, 19, 158]].map(([n, code, d, o, cl, en]) => `<div class="card col gap-m"><div class="row between">${o ? pill('باز', 'ok', true) : pill('بسته', 'out')}<span class="xs mut ltr">${code}</span></div><b class="h2">${n}</b><span class="sm mut">${d}</span><div class="row gap-l sm"><span><b class="num">${fa(cl)}</b> کلاس</span><span><b class="num">${fa(en)}</b> ثبت‌نام</span></div><div class="row gap-s">${o ? `<button type="button" class="btn bad-o sm" ${setA('close=1')}>بستن ترم</button>` : `<button type="button" class="btn sec sm">بازگشایی</button>`}<button type="button" class="btn ghost sm">ویرایش</button></div></div>`).join('')}</div>`, { mtitle: 'ترم‌ها', over: modal });
});

page('programs', {
  g: 'Staff & Director', en: 'Course catalog', fa: 'کاتالوگ دوره‌ها', path: '/dashboard/programs', role: 'staff',
  n: { goal: 'Maintain programs and their courses (level, default capacity, sessions, length).', pts: ['Programs as sections; each course row links to its public page status.', 'Capacity is bounded 1–10 and length 15–240 minutes, as the domain rules say.'], add: [] }
}, () => dash(S_ROLE(), 'programs', `
  ${head('کاتالوگ دوره‌ها', 'برنامه‌ها و دوره‌های زیرمجموعه', `<button type="button" class="btn sec">${ic('plus', 's')}برنامهٔ تازه</button><button type="button" class="btn pri">${ic('plus', 's')}دورهٔ تازه</button>`)}
  ${[['انگلیسی عمومی', 'EN-GEN', ['ge-a1', 'ge-a2', 'ge-b1', 'ge-b2']], ['آمادگی آزمون و مهارت', 'EN-SKL', ['ielts', 'speak']], ['کودکان', 'EN-KID', ['kids']], ['آلمانی', 'DE-GEN', ['de-a1']]].map(([n, code, ids]) => `<section class="col gap-s" data-wf="Program section"><div class="row gap-s"><b class="h3">${n}</b><span class="xs mut ltr">${code}</span><span class="ms-auto xs mut">${fa(ids.length)} دوره</span></div>${tbl(['دوره', 'سطح', { h: 'ظرفیت پیش‌فرض', e: 1 }, { h: 'جلسات', e: 1 }, { h: 'مدت', e: 1 }, 'صفحهٔ عمومی', ''], ids.map(id => { const c = course(id); return [`<span class="col" style="gap:0"><b class="sm">${c.fa}</b><span class="xs mut lat ltr" style="text-align:right">${c.en}</span></span>`, lvl(c.l), `<span class="num">${fa(c.cap)}</span>`, `<span class="num">${fa(c.s)}</span>`, `<span class="num">${fa(c.m)} دقیقه</span>`, id === 'de-a1' ? pill('پیش‌نویس') : pill('منتشرشده', 'ok'), `<a class="btn ghost xs" ${go('course-pages')}>صفحه</a>`]; }))}</section>`).join('')}`, { mtitle: 'کاتالوگ' }));

page('schedules', {
  g: 'Staff & Director', en: 'Weekly schedule', fa: 'برنامهٔ هفتگی', path: '/dashboard/schedules', role: 'staff',
  n: { goal: 'Set weekly slots per class, catch teacher conflicts, and generate sessions.', pts: ['Conflicts surface as a red note naming the teacher, day and time.', 'Generate sessions for 1–12 weeks with a preview of count and date range.', 'Teacher week view on desktop for context.'], add: [] }
}, () => {
  const w = +ui('wk', '8');
  return dash(S_ROLE(), 'schedules', `
    ${head('برنامهٔ هفتگی', 'زمان‌بندی هفتگی و ساخت جلسات', `<label class="inpw"><span class="sr">کلاس</span>${sel(['B1-پاییز-۰۲ · مریم صالحی', 'A2-پاییز-۰۱ · مریم صالحی', 'IELTS-پاییز-۰۱ · علی رضوانی'])}</label>`)}
    <div class="note bad" data-wf="Conflict detection">${ic('alert')}<span class="sm"><b>تداخل:</b> مریم صالحی دوشنبه ۱۸:۰۰ تا ۱۹:۳۰ در B1-پاییز-۰۲ و «جبرانی A2» هم‌زمان کلاس دارد.</span></div>
    <div class="split t-stack" style="--aside:360px">
      <section class="card col gap-m" data-wf="Slots for this class"><b class="h3">جلسات هفتگی B1-پاییز-۰۲</b>${tbl(['روز', 'شروع', 'پایان', 'مکان', ''], [['شنبه', '۱۸:۰۰', '۱۹:۳۰', 'آنلاین', ''], ['دوشنبه', '۱۸:۰۰', '۱۹:۳۰', 'آنلاین', pill('تداخل', 'bad')]].map(r => [`<b>${r[0]}</b>`, `<span class="num">${r[1]}</span>`, `<span class="num">${r[2]}</span>`, r[3], `<span class="row gap-xs">${r[4]}<button type="button" class="btn ghost xs ic" aria-label="ویرایش">${ic('edit', 's')}</button><button type="button" class="btn ghost xs ic" aria-label="حذف">${ic('trash', 's')}</button></span>`]))}
        <div class="row wrap-r gap-s" style="align-items:flex-end"><div style="flex:1 1 120px">${fld('روز', sel(WEEK.map(w2 => w2[0])))}</div><div style="flex:1 1 100px">${fld('شروع', inp('', '۱۸:۰۰', 'text', 'num'))}</div><div style="flex:1 1 100px">${fld('پایان', inp('', '۱۹:۳۰', 'text', 'num'))}</div><button type="button" class="btn soft" style="height:46px">${ic('plus', 's')}افزودن</button></div></section>
      <section class="card col gap-m" data-wf="Generate sessions 1–12 weeks"><b class="h3">ساخت جلسات</b><span class="sm mut">از روی برنامهٔ هفتگی، جلسات واقعی ساخته می‌شود.</span>
        <div class="row gap-s"><button type="button" class="btn sec ic" ${setA('wk=' + Math.max(1, w - 1))} aria-label="کمتر">${ic('chevR', 's')}</button><b class="h2 num grow" style="text-align:center">${fa(w)} هفته</b><button type="button" class="btn sec ic" ${setA('wk=' + Math.min(12, w + 1))} aria-label="بیشتر">${ic('chevL', 's')}</button></div>
        <div class="well sm">${fa(w * 2)} جلسه از شنبه ۲ آبان تا ${w > 6 ? '۲۴ آذر' : '۱۲ آذر'} ساخته می‌شود. جلسات موجود تکرار نمی‌شوند.</div><button type="button" class="btn pri block">ساخت ${fa(w * 2)} جلسه</button></section>
    </div>`, { mtitle: 'برنامهٔ هفتگی' });
});

page('fees', {
  g: 'Staff & Director', en: 'Fee plans', fa: 'شهریه', path: '/dashboard/fees', role: 'staff',
  n: { goal: 'Set course or class fees per term.', pts: ['Scope (course / class) and term are columns; a note says fee changes never touch issued invoices.', 'Activate-on-payment is shown read-only because it comes from server config.'], add: [] }
}, () => dash(S_ROLE(), 'fees', `
  ${head('شهریه', 'مبالغ به ریال', `<button type="button" class="btn pri">${ic('plus', 's')}طرح شهریهٔ تازه</button>`)}
  <div class="row wrap-r gap-m"><div class="note navy grow" style="min-width:260px">${ic('info')}<span class="sm">تغییر شهریه روی فاکتورهای صادرشده اثری ندارد؛ اقلام فاکتور در لحظهٔ صدور ثابت می‌شود.</span></div><div class="card s row gap-m"><span class="sm">فعال‌سازی ثبت‌نام با پرداخت</span>${pill('روشن · از تنظیمات سرور', 'teal')}</div></div>
  ${tbl(['دامنه', 'نام', 'ترم', { h: 'مبلغ', e: 1 }, 'آخرین تغییر', ''], [['دوره', 'انگلیسی عمومی ۱ · مبتدی', 'همهٔ ترم‌ها', 32000000], ['دوره', 'انگلیسی عمومی ۳ · متوسط', 'پاییز ۱۴۰۵', 36000000], ['دوره', 'آمادگی آیلتس آکادمیک', 'پاییز ۱۴۰۵', 52000000], ['کلاس', 'SC-پاییز-۰۱ · کلوپ مکالمه', 'پاییز ۱۴۰۵', 18000000]].map(([s, n, t, a]) => [pill(s, s === 'کلاس' ? 'navy' : ''), `<b class="sm">${n}</b>`, `<span class="xs">${t}</span>`, `<span class="num">${rial(a)}</span>`, '<span class="xs mut">۲۸ شهریور · لیلا مرادی</span>', `<button type="button" class="btn ghost xs">ویرایش</button>`]), { wf: 'Fee plans' })}`, { mtitle: 'شهریه' }));

page('debtors', {
  g: 'Staff & Director', en: 'Debtors & overdue', fa: 'بدهکاران و معوقه', path: '/dashboard/debtors', role: 'staff',
  n: { goal: 'Chase overdue invoices and record payments quickly.', pts: ['Totals first; rows sorted by days overdue with severity pills.', 'Record-payment modal supports partial payments, method, tracking code and receiver; payments are never deleted.', 'Phone numbers are copyable text, not tel: links.'], add: [] }
}, () => {
  const p = ui('rp') === '1';
  const modal = p ? `<div class="ov" role="dialog" aria-label="ثبت پرداخت"><div class="scrim" ${setA('rp=')}></div><div class="modal" data-wf="Record payment · partial allowed"><div class="row between"><b class="h2">ثبت پرداخت</b><button type="button" class="btn ghost ic" ${setA('rp=')} aria-label="بستن">${ic('x')}</button></div><div class="well row between sm"><span>کیان صادقی · INV-1405-0150</span><b class="num">مانده ${rial(36000000)}</b></div>${fld('مبلغ پرداخت', inp('', '۱۸٬۰۰۰٬۰۰۰', 'text', 'num'), 'پرداخت جزئی مجاز است.')}<div class="col gap-s"><span class="lbl">روش</span>${segc([['c', 'نقد'], ['k', 'کارت'], ['h', 'حواله']], ui('pm2', 'k'), 'pm2')}</div><div class="fgrid">${fld('کد پیگیری', inp('', '۸۸۲۱۴۵', 'text', 'ltr'))}${fld('دریافت‌کننده', inp('', 'لیلا مرادی'))}</div><div class="row gap-s"><button type="button" class="btn sec grow" ${setA('rp=')}>انصراف</button><button type="button" class="btn pri grow" ${setA('rp=;okp=1')}>ثبت پرداخت</button></div></div></div>` : '';
  return dash(S_ROLE(), 'debtors', `
    ${head('بدهکاران و معوقه', '', `<button type="button" class="btn sec">${ic('download', 's')}خروجی CSV</button>`)}
    <div class="g" style="--c:3;--ct:3;--cm:1">${kpi('کل مانده', rial(216000000), '۱۸ فاکتور باز', 'receipt', 'navy')}${kpi('معوق (سررسید گذشته)', rial(102000000), '۱۲ فاکتور', 'alert', 'bad', 'dn')}${kpi('بدهکاران', '۱۵ <small>نفر</small>', '۳ نفر بیش از ۱۴ روز', 'users', 'warn')}</div>
    ${tbl(['زبان‌آموز', 'کلاس', 'فاکتور', 'سررسید', { h: 'مانده', e: 1 }, ''], [['کیان صادقی', '۰۹۳۵۴۴۴۵۵۶۶', 'B1-پاییز-۰۲', 'INV-1405-0150', 21, 36000000], ['پارسا نوری', '۰۹۱۲۷۷۷۸۸۹۹', 'B1-پاییز-۰۲', 'INV-1405-0157', 9, 18000000], ['امیر حسینی', '۰۹۳۶۱۲۳۴۵۶۷', 'A2-پاییز-۰۱', 'INV-1405-0166', 4, 12000000], ['آرش محمدی', '۰۹۱۰۲۲۲۱۱۱۰', 'B1-پاییز-۰۲', 'INV-1405-0143', 0, 18000000]].map(([n, ph, c, inv, d, a]) => [`<span class="row gap-s">${av(n, 's')}<span class="col" style="gap:0"><b class="sm">${n}</b><span class="xs mut num ltr" style="user-select:all">${ph}</span></span></span>`, `<span class="xs">${c}</span>`, `<span class="xs num ltr">${inv}</span>`, d ? pill(`${fa(d)} روز گذشته`, d > 14 ? 'bad' : 'warn') : pill('سررسید ۳ آبان', 'out'), `<b class="num">${rial(a)}</b>`, `<button type="button" class="btn pri xs" ${setA('rp=1')}>ثبت پرداخت</button>`]), { wf: 'Debtors · days overdue as severity' })}
    ${ui('okp') === '1' ? toast('پرداخت ثبت شد؛ رسید صادر شد.') : ''}`, { mtitle: 'بدهکاران', over: modal });
});

page('revenue', {
  g: 'Staff & Director', en: 'Term revenue', fa: 'درآمد ترم', path: '/dashboard/revenue', role: 'director',
  n: { goal: 'Show invoiced vs collected vs outstanding for a term (director only).', pts: ['Stacked bars per course: collected (teal) and outstanding (grey), drawn to one scale.', 'Discounts and credit notes are separate figures so they are never mistaken for income.'], add: [] }
}, () => dash('director', 'revenue', `
  ${head('درآمد ترم', 'ترم پاییز ۱۴۰۵ · ارقام به میلیون ریال', `<label class="inpw"><span class="sr">ترم</span>${sel(['پاییز ۱۴۰۵', 'تابستان ۱۴۰۵'])}</label><button type="button" class="btn sec">${ic('download', 's')}CSV</button>`)}
  <div class="g" style="--c:4;--ct:2;--cm:2">${kpi('صادرشده', '۷۸۴', 'میلیون ریال · ۲۰۳ فاکتور')}${kpi('وصول‌شده', '۵۶۸', '۷۲٪ از صادرشده', 'checkC', 'ok', 'up')}${kpi('مانده', '۲۱۶', '۱۰۲ معوق', 'alert', 'warn')}${kpi('تخفیف و بستانکار', '۲۲', '۱۴ تخفیف · ۲ سند بستانکار', 'receipt', 'navy')}</div>
  <section class="card col gap-m" data-wf="Collected vs outstanding by course · one scale"><div class="row between wrap-r"><b class="h3">به تفکیک دوره</b><span class="row gap-m xs mut"><span class="row gap-xs"><i style="width:12px;height:12px;border-radius:3px;background:var(--teal)"></i>وصول‌شده</span><span class="row gap-xs"><i style="width:12px;height:12px;border-radius:3px;background:var(--line)"></i>مانده</span></span></div>
  ${cols([{ l: 'A1', v: 150, v2: 42 }, { l: 'A2', v: 102, v2: 34 }, { l: 'B1', v: 128, v2: 52 }, { l: 'B2', v: 60, v2: 16 }, { l: 'IELTS', v: 78, v2: 52 }, { l: 'مکالمه', v: 34, v2: 20 }, { l: 'کودکان', v: 16, v2: 0 }], 200, { h: 200, ticks: [0, 100, 200], label: 'درآمد وصول‌شده و مانده به تفکیک دوره' })}</section>
  ${tbl(['دوره', { h: 'صادرشده', e: 1 }, { h: 'وصول‌شده', e: 1 }, { h: 'مانده', e: 1 }, 'وصول'], [['انگلیسی عمومی ۱', 192, 150], ['انگلیسی عمومی ۲', 136, 102], ['انگلیسی عمومی ۳', 180, 128], ['آمادگی آیلتس', 130, 78]].map(([n, i, c]) => [`<b class="sm">${n}</b>`, `<span class="num">${fa(i)}</span>`, `<span class="num">${fa(c)}</span>`, `<span class="num">${fa(i - c)}</span>`, `<span class="row gap-s" style="min-width:110px">${bar(Math.round(c / i * 100))}<span class="xs num">${pct(Math.round(c / i * 100))}</span></span>`]))}`, { mtitle: 'درآمد ترم' }));

page('admit', {
  g: 'Staff & Director', en: 'Admit from placement', fa: 'پذیرش از تعیین سطح', path: '/dashboard/placement/admit', role: 'staff',
  n: { goal: 'Go from a placement result to an enrollment in one screen.', pts: ['Pick the student, see the latest result as a CEFR badge, then only same-level classes with free seats.', 'Enroll straight from the matching class row.'], add: [] }
}, () => dash(S_ROLE(), 'admit', `
  ${head('پذیرش از روی تعیین سطح', 'آخرین نتیجهٔ آزمون و کلاس‌های هم‌سطح با جای خالی')}
  <div class="split rev t-stack" style="--aside:340px">
    <aside class="col gap-m">
      ${search('جستجوی زبان‌آموز')}
      <div class="card col gap-m" data-wf="Selected student + latest result"><div class="row gap-m">${av('یاسمن قاسمی', 'l')}<div class="col grow" style="gap:0"><b class="h3">یاسمن قاسمی</b><span class="xs mut num ltr">۰۹۱۲۳۴۵۶۷۸۹</span></div></div><div class="well row gap-m">${lvl('B1', 'l')}<div class="col" style="gap:0"><b class="sm">سطح پیشنهادی آزمون</b><span class="xs mut">۲۴ مهر · ۱۶ از ۲۰ پاسخ درست</span></div></div><span class="xs mut">${ic('info', 's')} تلاش‌های تکمیل‌شده تغییرناپذیرند.</span></div>
      <div class="card s col gap-xs"><b class="sm" style="padding:2px 4px 6px">آزمون‌های اخیر</b>${[['بردیا اکبری', 'B2'], ['رها جعفری', 'A1'], ['امیر حسینی', 'A2']].map(([n, l]) => `<button type="button" class="row gap-s" style="padding:8px;border-radius:10px">${av(n, 's')}<span class="sm grow">${n}</span>${lvl(l)}</button>`).join('')}</div>
    </aside>
    <section class="col gap-m" data-wf="Matching classes · seats > 0"><div class="row between"><h2 class="h2">کلاس‌های B1 با جای خالی</h2><span class="sm mut">۳ کلاس</span></div>
      ${tbl(['کلاس', 'استاد', 'زمان', 'جای خالی', { h: 'شهریه', e: 1 }, ''], [['B1-پاییز-۰۲', 'مریم صالحی', 'شنبه و دوشنبه ۱۸:۰۰', 2], ['B1-پاییز-۰۴', 'سپیده فرهمند', 'یکشنبه و سه‌شنبه ۱۰:۰۰', 6], ['SC-پاییز-۰۱', 'سپیده فرهمند', 'شنبه و چهارشنبه ۱۶:۰۰', 2]].map(([c, t, w, s]) => [`<b class="sm">${c}</b>`, t, `<span class="xs">${w}</span>`, pill(`${fa(s)} جا`, s < 3 ? 'warn' : 'teal'), `<span class="num">${rial(c.startsWith('SC') ? 18000000 : 36000000)}</span>`, `<button type="button" class="btn pri xs" ${setA('adm=1')}>ثبت‌نام</button>`]))}
      ${ui('adm') === '1' ? `<div class="note" style="background:var(--ok-1);color:var(--ok)">${ic('checkC')}<span class="sm">یاسمن قاسمی در B1-پاییز-۰۲ ثبت‌نام شد (در انتظار پرداخت). فاکتور صادر شد.</span></div>` : ''}
    </section>
  </div>`, { mtitle: 'پذیرش' }));

page('placement-requests', {
  g: 'Staff & Director', en: 'Placement requests', fa: 'درخواست‌های تعیین سطح', path: '/dashboard/placement-requests', role: 'staff',
  n: { goal: 'Work the placement pipeline: call, schedule, finish.', pts: ['Kanban by status (new, contacted, scheduled, done, cancelled) on desktop and tablet; status chips + list on phones.', 'Card shows phone, language/level, preferred mode and time, and whether the SMS alert was sent.', 'Detail drawer for the staff note and status change.'], add: ['Kanban view (statuses already exist).'] }
}, () => {
  const ph_ = ui('ps', 'new'); const d = ui('pr') === '1';
  const R = { new: [['یاسمن قاسمی', '۰۹۱۲۳۴۵۶۷۸۹', 'انگلیسی · نمی‌دانم', 'گروهی · عصر', '۳ ساعت پیش', 1], ['بردیا اکبری', '۰۹۳۵۱۱۱۲۲۳۳', 'انگلیسی · B2', 'خصوصی · شب', '۵ ساعت پیش', 1], ['رها جعفری', '۰۹۱۹۸۷۶۵۴۳۲', 'آلمانی · A1', 'گروهی · صبح', 'دیروز', 0]], contacted: [['امیر حسینی', '۰۹۳۶۱۲۳۴۵۶۷', 'انگلیسی · A2', 'گروهی · عصر', '۲ روز پیش', 1]], scheduled: [['ترانه موسوی', '۰۹۱۲۰۰۰۱۱۲۲', 'انگلیسی · B1', 'نیمه‌خصوصی', 'آزمون: یکشنبه ۱۰:۰۰', 1]], done: [['الهام شریفی', '۰۹۱۲۹۹۹۸۸۷۷', 'آیلتس · B2', 'گروهی', 'B2+ · ثبت‌نام شد', 1]], cancel: [] };
  const COLS = [['new', 'جدید', 'warn'], ['contacted', 'تماس گرفته شد', 'navy'], ['scheduled', 'زمان‌بندی شد', 'teal'], ['done', 'انجام شد', 'ok'], ['cancel', 'لغو', 'out']];
  const card = ([n, p, l, m, t, sms]) => `<button type="button" class="card s col gap-s" style="text-align:start;width:100%" ${setA('pr=1')}><span class="row between"><b class="sm">${n}</b><span class="xs faint">${t}</span></span><span class="xs num ltr" style="text-align:right">${p}</span><span class="row wrap-r gap-xs">${pill(l, 'navy')}${pill(m, 'out')}</span><span class="xs ${sms ? 'mut' : ''}" style="${sms ? '' : 'color:var(--bad)'}">${ic(sms ? 'check' : 'alert', 's')} ${sms ? 'پیامک به پذیرش رفت' : 'پیامک ناموفق؛ درخواست ذخیره شد'}</span></button>`;
  const drawer = d ? `<div class="ov"><div class="scrim" ${setA('pr=')}></div><div class="drawer" data-wf="Request detail · status + staff note"><div class="row between"><b class="h2">یاسمن قاسمی</b><button type="button" class="btn ghost ic" ${setA('pr=')} aria-label="بستن">${ic('x')}</button></div><dl class="kv"><dt>موبایل</dt><dd class="num ltr" style="text-align:left;user-select:all">۰۹۱۲۳۴۵۶۷۸۹</dd><dt>سن</dt><dd>۲۸</dd><dt>زبان و سطح</dt><dd>انگلیسی · نمی‌دانم</dd><dt>نوع کلاس</dt><dd>گروهی آنلاین</dd><dt>زمان مناسب</dt><dd>عصرها</dd><dt>ثبت</dt><dd>امروز ۱۴:۱۲</dd></dl><div class="well sm">«برای کار به مکالمه نیاز دارم، چند سال پیش کلاس رفته‌ام.»</div><div class="col gap-s"><span class="lbl">وضعیت</span>${segc(COLS.slice(0, 4).map(c => [c[0], c[1]]), ui('prs', 'new'), 'prs')}</div>${fld('یادداشت پذیرش', area('مثلاً تماس گرفتم، جواب نداد', '', 3))}<div class="row gap-s" style="margin-top:auto"><a class="btn sec grow" ${go('users')}>ساخت حساب زبان‌آموز</a><button type="button" class="btn pri grow" ${setA('pr=')}>ذخیره</button></div></div></div>` : '';
  return dash(S_ROLE(), 'placement-requests', `
    ${head('درخواست‌های تعیین سطح', 'جدیدترین‌ها اول · از فرم عمومی سایت')}
    <div class="dt-only" style="overflow-x:auto" data-wf="Kanban by status"><div style="display:grid;grid-template-columns:repeat(5,minmax(220px,1fr));gap:14px;min-width:1000px">${COLS.map(([k, t, tone]) => `<div class="col gap-s" style="background:var(--line-2);border-radius:16px;padding:10px"><div class="row between" style="padding:4px 6px"><b class="sm">${t}</b>${pill(fa(R[k].length), tone)}</div>${R[k].map(card).join('') || '<p class="xs faint" style="padding:8px">موردی نیست</p>'}</div>`).join('')}</div></div>
    <div class="m-only col gap-m" data-wf="Phone · status chips + list">${chips(COLS.map(([k, t]) => [k, t, R[k].length]), ph_, 'ps', 'scroll')}${R[ph_].map(card).join('') || empty('phone', 'موردی نیست', 'وضعیت دیگری را انتخاب کنید.')}</div>`, { mtitle: 'درخواست‌ها', over: drawer });
});

page('reviews', {
  g: 'Staff & Director', en: 'Review moderation', fa: 'مدیریت نظرات', path: '/dashboard/reviews', role: 'staff',
  n: { goal: 'Approve or reject reviews before they go public.', pts: ['Queue first; each card says the target (teacher or institute), whether the enrollment was verified, and if it was edited (back in queue).', 'Public name preview (“Sara K.”) shown next to the full name for staff.'], add: [] }
}, () => dash(S_ROLE(), 'reviews', `
  ${head('نظرات', 'نظرها فقط پس از تأیید نمایش داده می‌شوند.')}
  ${tabs([['p', 'در انتظار', 3], ['a', 'تأییدشده', 324], ['r', 'ردشده', 11]], ui('rv', 'p'), 'rv')}
  <div class="toolbar">${chips([['all', 'همه'], ['t', 'دربارهٔ استاد'], ['i', 'دربارهٔ مؤسسه']], ui('rvt', 'all'), 'rvt')}</div>
  <div class="col gap-m" data-wf="Moderation cards">${[['سارا کریمی', 'سارا ک.', 'مریم صالحی', 5, 'کلاس کوچک یعنی هر جلسه حداقل چند بار حرف می‌زنم. گروه‌های دو نفره بهترین بخشش است.', 1, 0], ['کیان صادقی', 'کیان ص.', 'مؤسسه', 3, 'محتوا خوب است ولی دو بار جلسه دیر شروع شد.', 1, 1], ['امیر حسینی', 'امیر ح.', 'علی رضوانی', 5, 'برای آیلتس رایتینگ عالی بود.', 0, 0]].map(([n, pub_, tgt, r, txt, ver, edited]) => `<div class="card col gap-m"><div class="row wrap-r gap-s">${av(n, 's')}<b class="sm">${n}</b><span class="xs mut">نام عمومی: ${pub_}</span><span class="ms-auto">${stars(r)}</span></div><blockquote style="font-size:15px;line-height:1.95">«${txt}»</blockquote><div class="row wrap-r gap-s">${pill('دربارهٔ ' + tgt, 'navy')}${ver ? pill(ic('check', 's') + 'ثبت‌نام تأییدشده', 'ok') : pill('بدون کلاس با این استاد', 'bad')}${edited ? pill('ویرایش شد · دوباره در صف', 'warn') : ''}<span class="ms-auto row gap-s"><button type="button" class="btn bad-o sm">رد</button><button type="button" class="btn pri sm">تأیید</button></span></div></div>`).join('')}</div>`, { mtitle: 'نظرات' }));

page('teacher-profiles', {
  g: 'Staff & Director', en: 'Teacher profile editor', fa: 'ویرایش صفحهٔ اساتید', path: '/dashboard/teacher-profiles', role: 'staff',
  n: { goal: 'Publish one public profile per teacher.', pts: ['Languages × CEFR as a checkbox matrix, teaching modes as chips, publish switch with preview.', 'List of teachers with published state on the side; editor replaces it on phones.'], add: ['Intro video field.'] }
}, () => {
  const LV = ['Pre-A1', 'A1', 'A2', 'B1', 'B2', 'C1', 'C2'];
  return dash(S_ROLE(), 'teacher-profiles', `
    ${head('صفحهٔ اساتید', 'فقط پروفایل‌های منتشرشده در سایت دیده می‌شوند.')}
    <div class="split rev" style="--aside:280px;--aside-t:220px">
      <aside class="card s col gap-xs dt-only" data-wf="Teacher list">${D.teachers.map((t, i) => `<button type="button" class="row gap-s" style="padding:8px;border-radius:10px;text-align:start;${i === 0 ? 'background:var(--teal-1)' : ''}">${av(t.n, 's')}<span class="sm m6 grow">${t.n}</span>${i === 3 ? pill('پیش‌نویس') : ''}</button>`).join('')}</aside>
      <section class="card col gap-l" data-wf="Profile editor">
        <div class="row gap-l wrap-r">${ph('', 'width:96px;height:96px;border-radius:50%;flex:none', 'user')}<div class="col gap-s"><button type="button" class="btn sec sm">${ic('upload', 's')}عکس تازه</button><span class="xs mut">JPG یا PNG، مربعی</span></div><span class="ms-auto row gap-s sm m6">منتشرشده ${sw(true, 'انتشار')}</span></div>
        <div class="fgrid">${fld('نام نمایشی', inp('', 'مریم صالحی'))}${fld('تخصص کوتاه', inp('', 'انگلیسی عمومی و مکالمه'))}${fld('سال سابقه', inp('', '۹'))}${fld('ویدیوی معرفی', inp('لینک یا آپلود', '', 'text', 'ltr'), '', true)}</div>
        ${fld('دربارهٔ استاد', area('', 'کارشناسی ارشد آموزش زبان انگلیسی (TEFL) و گواهی CELTA…', 3))}
        <div class="col gap-s"><span class="lbl">زبان‌ها و سطح‌ها</span>${tbl(['زبان', ...LV], [['انگلیسی', ...LV.map((l, i) => `<input type="checkbox" ${i > 0 && i < 6 ? 'checked' : ''} aria-label="انگلیسی ${l}" style="width:18px;height:18px;accent-color:var(--teal)">`)], ['آلمانی', ...LV.map(l => `<input type="checkbox" aria-label="آلمانی ${l}" style="width:18px;height:18px;accent-color:var(--teal)">`)]], { scroll: 560 })}</div>
        <div class="col gap-s"><span class="lbl">نحوهٔ تدریس</span><div class="chips">${[['آنلاین', 1], ['گروهی', 1], ['خصوصی', 1], ['نیمه‌خصوصی', 0]].map(([m, o]) => `<button type="button" class="chip${on(o)}" aria-pressed="${!!o}">${o ? ic('check', 's') : ''}${m}</button>`).join('')}</div></div>
        <div class="row gap-s"><button type="button" class="btn pri">ذخیره</button><a class="btn ghost" ${go('teacher')}>${ic('ext', 's')}پیش‌نمایش در سایت</a></div>
      </section>
    </div>`, { mtitle: 'صفحهٔ اساتید' });
});

page('course-pages', {
  g: 'Staff & Director', en: 'Course page editor', fa: 'ویرایش صفحهٔ دوره‌ها', path: '/dashboard/course-pages', role: 'staff',
  n: { goal: 'Write the public text for each catalog course.', pts: ['Catalog facts (level, sessions, fee, open classes) are read-only here and labelled as coming from the catalog.', 'Highlights and syllabus are repeatable rows instead of one long text area.'], add: [] }
}, () => dash(S_ROLE(), 'course-pages', `
  ${head('صفحهٔ دوره‌ها', 'متن عمومی هر دورهٔ کاتالوگ')}
  <div class="split rev" style="--aside:300px;--aside-t:240px">
    <aside class="card s col gap-xs dt-only" data-wf="Catalog courses">${D.courses.map((c, i) => `<button type="button" class="row gap-s" style="padding:8px;border-radius:10px;text-align:start;${i === 2 ? 'background:var(--teal-1)' : ''}">${lvl(c.l)}<span class="sm m6 grow">${c.fa}</span>${c.id === 'de-a1' ? pill('پیش‌نویس') : ''}</button>`).join('')}</aside>
    <section class="card col gap-l" data-wf="Public text editor">
      <div class="well row wrap-r gap-l sm" data-wf="Read-only catalog facts">${lvl('B1')}<span>۲۴ جلسه</span><span>۹۰ دقیقه</span><span>تا ۱۰ نفر</span><span class="num">${rial(36000000)}</span><span class="xs mut ms-auto">${ic('lock', 's')} از کاتالوگ و شهریه</span></div>
      ${fld('خلاصه', area('', 'برای کسانی که می‌توانند گفت‌وگوی روزمرهٔ ساده داشته باشند…', 2))}
      ${fld('دربارهٔ دوره', area('', 'در این دوره بیشتر وقت کلاس صرف صحبت کردن می‌شود…', 4))}
      <div class="col gap-s"><span class="lbl">ویژگی‌ها</span>${['تجربه‌ها و برنامه‌هایتان را با جزئیات تعریف کنید', 'در فرودگاه، هتل و رستوران بدون نگرانی صحبت کنید'].map(x => `<div class="row gap-s"><span class="faint">${ic('drag', 's')}</span>${inp('', x)}<button type="button" class="btn ghost sm ic" aria-label="حذف">${ic('x', 's')}</button></div>`).join('')}<button type="button" class="btn ghost sm" style="align-self:flex-start">${ic('plus', 's')}ویژگی تازه</button></div>
      <div class="col gap-s"><span class="lbl">سرفصل‌ها</span>${['Life stories', 'Plans & predictions', 'Travel'].map((x, i) => `<div class="row gap-s"><b class="lat faint" style="width:24px">${i + 1}</b>${inp('', x, 'text', 'ltr lat')}<button type="button" class="btn ghost sm ic" aria-label="حذف">${ic('x', 's')}</button></div>`).join('')}</div>
      <div class="row wrap-r gap-s"><button type="button" class="btn pri">ذخیره</button><a class="btn ghost" ${go('course')}>${ic('ext', 's')}پیش‌نمایش</a><span class="ms-auto row gap-s sm m6">منتشرشده ${sw(true, 'انتشار')}</span></div>
    </section>
  </div>`, { mtitle: 'صفحهٔ دوره‌ها' }));

page('audit', {
  g: 'Staff & Director', en: 'Audit log', fa: 'حسابرسی', path: '/dashboard/audit', role: 'director',
  n: { goal: 'Answer “who changed what, when” for money, enrollment and term actions.', pts: ['Filter by person, action type and date range.', 'Each entry reads as a sentence with before → after values.'], add: [] }
}, () => dash('director', 'audit', `
  ${head('حسابرسی', 'رویدادهای مالی، ثبت‌نام و ترم', `<button type="button" class="btn sec">${ic('download', 's')}CSV</button>`)}
  <div class="toolbar">${search('جستجو در رویدادها')}${sel(['همهٔ کاربران', 'لیلا مرادی', 'فرهاد کاظمی'])}${sel(['همهٔ عملیات', 'پرداخت', 'ثبت‌نام', 'فاکتور', 'ترم'])}</div>
  ${tbl(['زمان', 'کاربر', 'عملیات', 'جزئیات'], [['امروز ۱۷:۰۲', 'لیلا مرادی', pill('پرداخت', 'ok'), `پرداخت <b class="num">۱۸٬۰۰۰٬۰۰۰ ریال</b> برای <span class="ltr num">INV-1405-0143</span> (کارت · ۸۸۲۱۴۵)`], ['امروز ۱۲:۴۰', 'لیلا مرادی', pill('ثبت‌نام', 'navy'), 'آرش محمدی · B1-پاییز-۰۲: در انتظار پرداخت ← فعال'], ['دیروز ۱۸:۱۵', 'فرهاد کاظمی', pill('تخفیف', 'warn'), 'تخفیف ۱۰٪ روی <span class="ltr num">INV-1405-0157</span> · دلیل: خواهر و برادر'], ['دیروز ۰۹:۰۵', 'فرهاد کاظمی', pill('فاکتور', 'bad'), 'ابطال <span class="ltr num">INV-1405-0121</span> · سند بستانکار صادر شد'], ['۲۰ مهر', 'لیلا مرادی', pill('ترم'), 'ترم تابستان ۱۴۰۵ بسته شد']].map(([t, u, a, d]) => [`<span class="xs num">${t}</span>`, `<span class="row gap-s">${av(u, 's')}<span class="sm">${u}</span></span>`, a, `<span class="sm">${d}</span>`]), { wf: 'Audit entries · sentence with before → after' })}`, { mtitle: 'حسابرسی' }));

/* ================= DEVELOPER ================= */
page('session-quality', {
  g: 'Developer', en: 'Session quality', fa: 'کیفیت جلسه', path: '/dashboard/session-quality', role: 'dev',
  n: { goal: 'Debug live-class network quality from recent samples.', pts: ['Packet-loss proxy over time as a line, threshold band at 5%.', 'Sample table with session, user and route (direct vs TURN relay).', 'Developer nav is tools-only, as P097 requires.'], add: [] }
}, () => {
  const pts = [1.2, 0.8, 1.6, 2.1, 1.4, 6.8, 4.2, 1.9, 1.1, 0.9, 1.3, 2.4, 1.7, 0.6, 0.8, 1.0, 3.2, 1.4, 1.1, 0.7];
  const W = 640, H = 180, max = 8;
  const poly = pts.map((v, i) => `${(i / (pts.length - 1) * W).toFixed(1)},${(H - v / max * H).toFixed(1)}`).join(' ');
  return dash('dev', 'session-quality', `
    ${head('کیفیت جلسه', 'نمونه‌های اخیر packet-loss proxy از کلاس زنده (حافظهٔ سرور) · هر ۵ ثانیه', `<button type="button" class="btn sec">${ic('rotate', 's')}تازه‌سازی</button>`)}
    <div class="g" style="--c:3;--ct:3;--cm:1">${kpi('میانگین packet loss', '۱٫۸٪', '۲۰ نمونهٔ اخیر', 'signal')}${kpi('بیشینه', '۶٫۸٪', 'B1-پاییز-۰۲ · کیان ص.', 'alert', 'warn')}${kpi('اتصال از TURN', '۲۷٪', 'بقیه مستقیم', 'wifi', 'navy')}</div>
    <section class="card col gap-m" data-wf="Packet loss over time · 5% threshold"><b class="h3">packet loss در ۱۰۰ ثانیهٔ اخیر</b>
      <div style="display:grid;grid-template-columns:40px minmax(0,1fr);gap:8px"><div style="position:relative;height:${H}px" class="xs faint">${[0, 4, 8].map(t => `<span style="position:absolute;inset-inline-end:0;bottom:${t / max * H - 8}px">${fa(t)}٪</span>`).join('')}</div>
      <svg viewBox="0 0 ${W} ${H}" preserveAspectRatio="none" style="width:100%;height:${H}px;display:block" role="img" aria-label="نمودار packet loss"><rect x="0" y="0" width="${W}" height="${H - 5 / max * H}" fill="var(--bad-1)" opacity=".6"/><line x1="0" x2="${W}" y1="${H - 5 / max * H}" y2="${H - 5 / max * H}" stroke="var(--bad)" stroke-dasharray="4 4" stroke-width="1"/><line x1="0" x2="${W}" y1="${H / 2}" y2="${H / 2}" stroke="var(--line-2)"/><polyline points="${poly}" fill="none" stroke="var(--teal)" stroke-width="2.5" stroke-linejoin="round" vector-effect="non-scaling-stroke"/><circle cx="${(5 / (pts.length - 1) * W).toFixed(1)}" cy="${(H - 6.8 / max * H).toFixed(1)}" r="5" fill="var(--bad)"/></svg></div></section>
    ${tbl(['زمان', 'جلسه', 'کاربر', { h: 'packet loss', e: 1 }, 'مسیر'], [['۱۸:۴۲:۰۵', 'B1-پاییز-۰۲ #7', 'کیان صادقی', 6.8, 'TURN'], ['۱۸:۴۲:۰۰', 'B1-پاییز-۰۲ #7', 'نیما احمدی', 1.4, 'مستقیم'], ['۱۸:۴۱:۵۵', 'B1-پاییز-۰۲ #7', 'مریم صالحی', 0.6, 'مستقیم'], ['۱۸:۴۱:۵۰', 'IELTS-پاییز-۰۱ #6', 'الهام شریفی', 2.1, 'TURN']].map(([t, s, u, p, r]) => [`<span class="num xs">${t}</span>`, `<span class="xs ltr">${s}</span>`, u, `<b class="num" style="color:${p > 5 ? 'var(--bad)' : 'inherit'}">${fa(p)}٪</b>`, pill(r, r === 'TURN' ? 'navy' : 'out')]))}`, { mtitle: 'کیفیت جلسه' });
});

page('features', {
  g: 'Developer', en: 'Feature flags', fa: 'پرچم‌ها و تنظیمات', path: '/dashboard/features', role: 'dev',
  n: { goal: 'See the server’s policy flags at a glance (read-only).', pts: ['Grouped by area (billing, SMS, rate limits, certificates) with key, value and source.', 'States plainly that changes need an env edit and an API restart; there is no runtime toggle.'], add: [] }
}, () => dash('dev', 'features', `
  ${head('پرچم‌ها و تنظیمات', 'این مقادیر از پیکربندی سرور می‌آیند.', `<button type="button" class="btn sec">${ic('rotate', 's')}نوسازی</button>`)}
  <div class="note navy">${ic('info')}<span class="sm">برای تغییر، env را عوض کنید و API را ری‌استارت کنید. تغییر لحظه‌ای وجود ندارد.</span></div>
  ${[['مالی', [['فعال‌سازی ثبت‌نام با پرداخت', 'Billing:ActivateOnPayment', 'true', '.env'], ['درگاه آنلاین', 'Billing:OnlineGateway', 'Sandbox', 'appsettings.json'], ['مهلت پیش‌فرض فاکتور (روز)', 'Billing:DefaultDueDays', '14', 'appsettings.json']]], ['پیامک', [['ارسال پیامک', 'Sms:Enabled', 'false', '.env'], ['شماره‌های اعلان تعیین سطح', 'Sms:PlacementNotifyNumbers', '0912…0295', 'appsettings.json']]], ['محدودیت نرخ', [['ورود', 'RateLimiting:Login', '5 / min', 'appsettings.json'], ['فرم عمومی', 'RateLimiting:PublicForm', '3 / 10 min', 'appsettings.json']]], ['گواهی', [['حد نصاب حضور', 'Certificates:AttendanceThreshold', '80', 'appsettings.json'], ['حداقل نمرهٔ پایان دوره', 'Certificates:CompletionMinGrade', '70', 'appsettings.json']]]].map(([g, rows]) => `<section class="col gap-s" data-wf="Flag group"><b class="h3">${g}</b>${tbl(['نام', 'کلید', 'مقدار', 'منبع'], rows.map(([n, k, v, s]) => [`<span class="sm">${n}</span>`, `<code class="ltr xs" style="font-family:'IBM Plex Mono',monospace">${k}</code>`, pill(`<span class="ltr">${v}</span>`, v === 'true' ? 'ok' : v === 'false' ? 'bad' : 'navy'), `<span class="xs mut ltr">${s}</span>`]))}</section>`).join('')}`, { mtitle: 'پرچم‌ها' }));
