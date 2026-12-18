# انتشار محلی بدون GitHub Actions

اسکریپت `release.ps1` در ریشه `tobe-dev`، ایمیج‌ها را با Docker Desktop می‌سازد، به Docker Hub می‌فرستد و سپس با SSH و رمز عبور، اسکریپت موجود `/opt/tobe-prod/deploy.sh` را اجرا می‌کند. فایل `.env` محلی به سرور ارسال نمی‌شود و جایگزین `.env` سرور نیست.

## آماده‌سازی یک‌باره

Docker Desktop را در حالت Linux containers اجرا کنید. Git و PowerShell و ماژول زیر لازم است:

```powershell
Install-Module Posh-SSH -Scope CurrentUser -Repository PSGallery
```

متغیرهای زیر را به `.env` موجود در ریشه `tobe-dev` اضافه کنید. `.env.example` فقط الگوست؛ رمز واقعی را در آن ننویسید:

```dotenv
DOCKER_USERNAME=your-dockerhub-user
DOCKERHUB_TOKEN=your-dockerhub-access-token
RELEASE_SSH_HOST=203.0.113.10
RELEASE_SSH_PORT=22
RELEASE_SSH_USER=deploy
RELEASE_SSH_PASSWORD='your-server-password'
RELEASE_PLATFORM=linux/amd64
RELEASE_SITE_URL=https://2blanguage.com
RELEASE_SITE_NAME=کالج زبان tobe
```

اگر قبلاً `docker login` انجام داده‌اید، `DOCKERHUB_TOKEN` می‌تواند خالی باشد. رمز و مقادیر `.env` به‌صورت literal خوانده می‌شوند؛ `$` یا `#` در مقدار اجرا یا expand نمی‌شود. نقل‌قول بیرونی حذف می‌شود. از مقدار چندخطی استفاده نکنید.

`RELEASE_SITE_URL` مخصوص build عملیاتی است؛ مقدار توسعه‌ای `NEXT_PUBLIC_SITE_URL` در `.env` محلی را تغییر ندهید. مقدار عمومی Next.js هنگام build در ایمیج قرار می‌گیرد. معماری پیش‌فرض `linux/amd64` است؛ برای سرور ARM مقدار `linux/arm64` بدهید.

حساب SSH باید اجازه اجرای Docker و نوشتن در `/opt/tobe-prod` داشته باشد؛ اسکریپت از sudo تعاملی استفاده نمی‌کند. سرور باید Docker Compose، checkout صحیح `tobe-prod`، `.env` عملیاتی، سرویس‌های پایه و دسترسی pull به Docker Hub داشته باشد. در اولین اتصال، fingerprint میزبان را با مقدار معتبر سرور مقایسه و تأیید کنید؛ اسکریپت بررسی کلید میزبان را دور نمی‌زند.

## اجرا

ابتدا تغییرات موردنظر را خودتان commit کنید. build واقعی فقط روی working tree تمیز اجرا می‌شود تا SHA روی ایمیج دقیقاً معرف کد باشد. اسکریپت commit یا push کد به GitHub انجام نمی‌دهد.

```powershell
cd C:\fallahi\tobe-dev
.\release.ps1 -Plan
.\release.ps1 -Target all
```

اگر اجرای فایل PowerShell مسدود بود، برای همان اجرا:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\release.ps1 -Target all
```

حالت‌های دیگر:

```powershell
.\release.ps1 -Target backend
.\release.ps1 -Target frontend
.\release.ps1 -Target all -PushOnly
.\release.ps1 -Target all -DeployOnly -Tag FULL_GIT_SHA
```

در `-Plan` هیچ Docker build/login/push یا SSH انجام نمی‌شود. `-PushOnly` هیچ اتصالی به سرور ندارد. `-DeployOnly` ایمیج موجود را مستقر می‌کند و SHA نسخه موجود در Docker Hub را می‌گیرد. هنگام `all`، هر دو ایمیج باید با همان تگ موجود باشند.

ابتدا همه buildهای انتخاب‌شده موفق می‌شوند؛ سپس push انجام می‌شود و فقط پس از موفقیت همه pushها، SSH اجرا می‌شود. خرابی push ممکن است یک ایمیج را در Hub باقی بگذارد، ولی استقرار آغاز نمی‌شود. اسکریپت سرور ابتدا frontend و سپس backend را بازسازی می‌کند؛ استقرار اتمیک و rollback خودکار ندارد. وضعیت و خطاها در `/opt/tobe-prod/logs/deploy.log` ثبت می‌شود. rollback موجود روی سرور: `./deploy.sh rollback all`؛ این فرمان دیتابیس را rollback نمی‌کند.

## پیش‌نیازهای همین نسخه پروژه

- baseline جدید فقط روی دیتابیس تازه اعتبارسنجی شده است. این اسکریپت migration یا انتقال داده قدیمی انجام نمی‌دهد؛ API با migration اجرا‌نشده متوقف می‌شود. پیش از استقرار روی دیتابیس موجود، انتقال داده باید جداگانه بررسی و آزمایش شود.
- Compose عملیاتی هنوز به مسیر و volume پایدار `DataProtection__KeyRingPath` برای کلیدهای پرداخت نیاز دارد.
- OAuth محافظت‌شده MCP همچنان عمداً محدود به Development/Staging است. اسکریپت انتشار این مجوز را تغییر نمی‌دهد.

## اعتبارسنجی و پاکسازی

تست آفلاین `scripts/tests/release-contract.ps1` از جایگزین‌های Git/Docker/SSH استفاده می‌کند و به هیچ میزبان واقعی متصل نمی‌شود. تست syntax و حالت Plan با مقادیر ساختگی هم اجرا می‌شود. build/push واقعی و استقرار سرور در این تغییر انجام نشده است.

۴۰ لاگ موقت ریشه به `.artifacts/repair-logs/` منتقل شدند؛ این پوشه در Git نادیده گرفته می‌شود. فایل راهنمای قدیمی و غیرقابل‌اجرای `deploy.sh` از ریشه توسعه حذف شد؛ اسکریپت واقعی در مخزن عملیاتی باقی است. مستندات، راهنمای PDF، سورس، تست‌ها و تنظیمات توسعه حفظ شدند.

منبع رفتار SSH: [مستندات Posh-SSH](https://github.com/darkoperator/Posh-SSH/blob/master/docs/New-SSHSession.md).
