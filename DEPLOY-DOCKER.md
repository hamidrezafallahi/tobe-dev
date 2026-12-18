# ساخت و انتشار ایمیج tobe-dev با تگ مشخص

این راهنما برای اجرای دستی در PowerShell ویندوز است. Docker Desktop باید روشن و روی Linux containers باشد. نام‌ها مطابق Compose پروژه tobe-prod هستند. repositoryهای institute-backend و institute-frontend باید در حساب Docker Hub شما وجود داشته باشند؛ برای کد خصوصی visibility مناسب انتخاب کنید.

## ساخت محلی

تگ و نام کاربری را تنظیم کنید. SiteUrl باید دامنه واقعی همین محیط باشد؛ مقادیر NEXT_PUBLIC در زمان build وارد خروجی فرانت می‌شوند. اسرار را در build args یا ایمیج قرار ندهید.

```powershell
Set-Location C:\fallahi\tobe-dev
$DockerUser = "hamidrezafalahi"
$ImageTag = "2026.12.18-1"
$SiteUrl = "https://hamidrezafallahi.ir"

docker build -f .\BackEnd\Dockerfile.prod -t "${DockerUser}/institute-backend:${ImageTag}" .\BackEnd
if ($LASTEXITCODE -ne 0) { throw "Backend build failed; stop before push." }

docker build -f .\FrontEnd\Dockerfile.prod -t "${DockerUser}/institute-frontend:${ImageTag}" --build-arg "NEXT_PUBLIC_SITE_URL=$SiteUrl" .\FrontEnd
if ($LASTEXITCODE -ne 0) { throw "Frontend build failed; stop before push." }

docker image inspect "${DockerUser}/institute-backend:${ImageTag}" --format '{{.Id}}'
if ($LASTEXITCODE -ne 0) { throw "Backend image/tag missing." }
docker image inspect "${DockerUser}/institute-frontend:${ImageTag}" --format '{{.Id}}'
if ($LASTEXITCODE -ne 0) { throw "Frontend image/tag missing." }
```

## ارسال به Docker Hub

این مرحله را پس از موفقیت ساخت و بررسی تگ‌ها اجرا کنید. در نشست جدید PowerShell، DockerUser و ImageTag را دوباره با همان مقادیر تعریف کنید.

```powershell
docker login
if ($LASTEXITCODE -ne 0) { throw "Docker login failed." }

docker push "${DockerUser}/institute-backend:${ImageTag}"
if ($LASTEXITCODE -ne 0) { throw "Backend push failed; do not deploy." }

docker push "${DockerUser}/institute-frontend:${ImageTag}"
if ($LASTEXITCODE -ne 0) { throw "Frontend push failed; do not deploy." }
```

تنها پس از موفقیت هر دو push، تگ سرور را تغییر دهید. پیش‌نیاز معماری: ایمیج ساخته‌شده باید با معماری سرور سازگار باشد؛ برای سرور با معماری متفاوت از buildx با platform مناسب استفاده کنید.

## رفع خطاهای انتشار

### ResolvePackageAssets و مسیر NuGet ویندوز در کانتینر لینوکس

فایل BackEnd/.dockerignore این پروژه از قبل **/obj/ و **/bin/ را دارد تا خروجی ساخت ویندوز وارد کانتینر لینوکس نشود. هنگام build حتماً همان context پوشه BackEnd در دستور بالا را استفاده کنید. اگر خطای MSB4018 شامل مسیر NuGet ویندوز بود، بررسی کنید فایل ignore تغییر نکرده باشد و Dockerfile-specific ignore دیگری آن را جایگزین نکرده باشد؛ سپس یک بار با --no-cache بیلد کنید. مسیر ویندوز را داخل لینوکس نسازید.

### tag does not exist

این خطا یعنی ایمیجی با همین نام و تگ در Docker محلی و context فعلی موجود نیست؛ خطای احراز هویت Docker Hub نیست. لینک View build details به‌تنهایی موفقیت بیلد را ثابت نمی‌کند.

ابتدا نام و تگ‌های محلی و context را ببینید:

```powershell
docker context show
docker image ls
docker image inspect "${DockerUser}/institute-backend:${ImageTag}"
```

اگر تگ موجود نیست، دستور build بک‌اند بالا را دوباره اجرا کنید و اولین خطای واقعی build را رفع کنید. اسکریپت بالا در صورت شکست متوقف می‌شود. فقط بعد از موفقیت inspect، push کنید. اگر ایمیج صحیح از قبل با تگ دیگری موجود است، همان ایمیج را تگ بزنید (مقادیر نمونه را جایگزین کنید):

```powershell
docker tag EXISTING_IMAGE:OLD_TAG "${DockerUser}/institute-backend:${ImageTag}"
```

اگر قبلاً با buildx و builder جداگانه ساخته‌اید، برای ورود نتیجه به Docker محلی از buildx build --load استفاده کنید؛ خروجی صرفاً cache قابل docker push نیست.

### lookup registry-1.docker.io: no such host

این خطا نشان می‌دهد Docker Desktop نتوانسته نام رجیستری را به IP تبدیل کند. Waiting برای لایه‌ها نشانه موفقیت ارسال نیست. عبارت no HTTPS proxy یعنی اتصال مستقیم انتخاب شده؛ فقط در صورتی باید پراکسی تنظیم کنید که شبکه شما به آن نیاز دارد.

در PowerShell بررسی کنید:

```powershell
Resolve-DnsName registry-1.docker.io
Test-NetConnection registry-1.docker.io -Port 443
curl.exe -I https://registry-1.docker.io/v2/
```

پاسخ HTTP 401 از مسیر /v2/ بدون ورود، طبیعی است و دسترسی HTTP به رجیستری را نشان می‌دهد. موفقیت تست‌های ویندوز تضمین نمی‌کند مسیر شبکه Docker Desktop هم سالم است.

1. اگر Resolve-DnsName شکست خورد، اتصال اینترنت، DNS کارت شبکه و DNS نرم‌افزار VPN را بررسی کنید؛ با شبکه سالم دیگری هم آزمایش کنید.
2. اگر اینترنت فقط از پراکسی/VPN برنامه‌ای عبور می‌کند، در Docker Desktop، Settings بخش Proxies را باز کنید (در بعضی نسخه‌ها زیر Resources). System proxy یا آدرس واقعی HTTP/HTTPS proxy خودتان را تنظیم کنید؛ پورت را از برنامه پراکسی بگیرید و حدس نزنید. اگر Containers proxy جداگانه نمایش داده می‌شود، تنظیم آن را هم با مسیر اتصال هماهنگ کنید.
3. تغییر تنظیمات را اعمال کنید و Docker Desktop را Restart کنید. رجیستری نباید در bypass پراکسی قرار گرفته باشد اگر اتصال مستقیم شبکه کار نمی‌کند.
4. بعد از رفع ارتباط، همان دستور push را تکرار کنید؛ برای خطای شبکه نیازی به build دوباره فرانت نیست.

از IP ثابت در hosts، غیرفعال کردن TLS یا insecure registry برای Docker Hub استفاده نکنید.

مرجع: [تنظیمات پراکسی Docker Desktop](https://docs.docker.com/desktop/settings-and-maintenance/settings/) و [شبکه Docker Desktop](https://docs.docker.com/desktop/features/networking/).

## انتخاب تگ روی سرور

در پوشه production همین پروژه، مقادیر زیر را در فایل موجود .env ویرایش کنید؛ سایر تنظیمات را حفظ کنید:

```dotenv
DOCKER_USERNAME=hamidrezafalahi
institute-backend_IMAGE_TAG=2026.12.18-1
FRONTEND_IMAGE_TAG=2026.12.18-1
```

سپس روی سرور داخل پوشه‌ای که docker-compose.prod.yml دارد اجرا کنید (برای repository خصوصی ابتدا docker login):

```bash
docker compose -f docker-compose.prod.yml pull backend frontend
# فقط پس از موفقیت pull:
docker compose -f docker-compose.prod.yml up -d backend frontend
docker compose -f docker-compose.prod.yml ps
docker compose -f docker-compose.prod.yml logs --tail=100 backend frontend
```

برای هر انتشار تگ تازه بدهید و تگ منتشرشده را بازنویسی نکنید. تگ بک‌اند و فرانت می‌تواند مستقل باشد. برای بازگشت، تگ نسخه قبلی را در .env تنظیم و pull و up را تکرار کنید؛ بازگشت ایمیج، تغییرات دیتابیس را برنمی‌گرداند و سازگاری آن باید جداگانه بررسی شود.

