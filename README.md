# GIGA Bench

**A free, friendly tool to install, tune and benchmark [HelixSR](https://github.com/lonewolf0622/HelixSR) in your games — in Arabic and English.**

> 🧪 Beta. Download `GIGA_Bench.exe` from [Releases](https://github.com/mohameddztlm/GIGA-Bench/releases) and run it: nothing to install.
> Windows may show "Windows protected your PC" (new, unsigned file): click **More info** → **Run anyway**.

[العربية](#العربية)

## What it does

- Finds your installed games (Steam, Epic, GOG, Xbox) and shows them with their cover art and drive.
- Installs HelixSR into a game with one click, backs up the game files first, and restores them on removal.
- Checks before installing: upscaler support (DLSS / FSR / XeSS), anti-cheat, write access, game closed.
- Benchmarks HelixSR settings on your GPU and picks the best one for you.
- Shows in the game (RTSS, under MSI Afterburner) whether HelixSR is really working, with model, quality and the game's upscaler option.
- GIGA levels: Best picture, Balanced, Performance, Max performance — or every setting by hand.
- Updates page with notifications, and problem reports straight to GitHub.
- Always shows what it is doing in a status bar and a full log.
- Arabic (right-to-left) and English interface.

## How HelixSR is handled

GIGA Bench is an installer and tuning front-end. It does **not** contain or redistribute any HelixSR, NVIDIA, AMD or Intel files:

1. HelixSR is downloaded unchanged from its [official releases](https://github.com/lonewolf0622/HelixSR/releases).
2. HelixSR's own setup downloads the official NVIDIA DLSS library **after you agree**, and builds the network **on your PC only**.
3. The built network is yours alone. **Do not share or upload it.**

## Build from source

Requirements: Windows 10/11 (x64).

1. Run `build.bat`. It installs the .NET SDK automatically if it is missing, builds the tool and starts it.
2. The ready tool is `dist\GIGA_Bench.exe`. It runs on any Windows PC without installing anything.

## Reporting a problem

Use **Report a problem** inside the tool: it opens a pre-filled issue here and prepares your log file. Or open an issue with the *Bug report* template.

## Credits

- **HelixSR** by [lonewolf0622](https://github.com/lonewolf0622/HelixSR).
- **HelixSR Scaler**, based on [OptiScaler](https://github.com/optiscaler/OptiScaler) (GPL-3.0).
- DLSS is a trademark of NVIDIA Corporation. FSR is a trademark of AMD. XeSS is a trademark of Intel.

GIGA Bench is an independent project by the [GIGA PC](https://www.youtube.com/results?search_query=GIGA+PC) YouTube channel and is **not affiliated with NVIDIA, AMD, Intel or the HelixSR developer**.

## Anti-cheat warning

Do not use HelixSR in online games with anti-cheat (EasyAntiCheat, BattlEye, …). Modified game files can get your account banned. GIGA Bench warns you when it detects anti-cheat.

## License

GIGA Bench source code: [MIT](LICENSE).

---

<div dir="rtl">

## العربية

**GIGA Bench أداة مجانية لتثبيت [HelixSR](https://github.com/lonewolf0622/HelixSR) في ألعابك وضبطه وقياس أدائه، بواجهة عربية وإنجليزية.**

> 🧪 نسخة تجريبية. حمّل `GIGA_Bench.exe` من صفحة [Releases](https://github.com/mohameddztlm/GIGA-Bench/releases) وشغّله مباشرة، لا يحتاج تثبيت.
> قد يظهر "Windows protected your PC" لأن الملف جديد وغير موقّع: اضغط **More info** ثم **Run anyway**.

### ماذا تفعل
- تجد ألعابك المثبتة (Steam و Epic و GOG و Xbox) وتعرضها بصورها وحرف القرص.
- تثبّت HelixSR في اللعبة بضغطة، وتحفظ نسخة من ملفات اللعبة قبل ذلك، وترجعها كما كانت عند الإزالة.
- تفحص قبل التثبيت: هل تدعم اللعبة DLSS أو FSR أو XeSS، وهل فيها مانع غش، وهل المجلد قابل للكتابة، وهل اللعبة مغلقة.
- تقيس إعدادات HelixSR على كرتك وتختار لك الأفضل.
- تعرض دائما ما تفعله في شريط الحالة وفي سجل كامل.

### كيف نتعامل مع HelixSR
الأداة لا تحتوي ولا توزّع أي ملف من HelixSR أو NVIDIA أو AMD أو Intel:
1. HelixSR يُحمّل كما هو من صفحته الرسمية.
2. إعداد HelixSR نفسه يحمّل ملف DLSS الرسمي من NVIDIA **بعد موافقتك**، ويبني الشبكة **على جهازك فقط**.
3. الشبكة التي تُبنى خاصة بك وحدك: **لا تشاركها ولا ترفعها**.

### البناء من الكود
شغّل `build.bat`. يثبّت .NET تلقائيا إذا لم يكن موجودا، ثم يبني الأداة ويفتحها. الأداة الجاهزة هي `dist\GIGA_Bench.exe`.

### الشكر
- **HelixSR** من صنع [lonewolf0622](https://github.com/lonewolf0622/HelixSR).
- **HelixSR Scaler** مبني على [OptiScaler](https://github.com/optiscaler/OptiScaler) برخصة GPL-3.0.
- DLSS علامة تجارية لـ NVIDIA، و FSR لـ AMD، و XeSS لـ Intel.

GIGA Bench مشروع مستقل من قناة GIGA PC على يوتيوب، **وليس تابعا لـ NVIDIA أو AMD أو Intel أو لمطوّر HelixSR**.

### تحذير مانع الغش
لا تستعمل HelixSR في الألعاب الجماعية التي فيها مانع غش (EasyAntiCheat أو BattlEye ...)، لأن تعديل ملفات اللعبة قد يسبب حظر حسابك.

</div>
