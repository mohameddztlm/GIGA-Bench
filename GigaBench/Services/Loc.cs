using System.ComponentModel;
using System.Windows;

namespace GigaBench.Services;

/// <summary>
/// Arabic / English texts. XAML binds with {Binding [Key], Source={x:Static svc:Loc.Instance}}.
/// Switching the language refreshes every bound text and the window direction (RTL / LTR).
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    private static readonly Dictionary<string, string> Ar = new()
    {
        ["App_Subtitle"] = "تثبيت HelixSR وضبطه وقياس أدائه",
        ["Nav_Library"] = "مكتبة الألعاب",
        ["Nav_Settings"] = "الإعدادات",
        ["Nav_About"] = "حول الأداة",
        ["Lang_Switch"] = "English",

        ["Library_Title"] = "مكتبة الألعاب",
        ["Library_Subtitle"] = "ألعابك من Steam و Epic و GOG و Xbox في مكان واحد",
        ["Library_Search_Placeholder"] = "ابحث عن لعبة...",
        ["Library_Scan"] = "بحث عن الألعاب",
        ["Library_AddManual"] = "إضافة لعبة يدويا",
        ["Library_Empty_Title"] = "لم يتم البحث عن الألعاب بعد",
        ["Library_Empty_Text"] = "اضغط \"بحث عن الألعاب\" وستجد الأداة ألعابك المثبتة. وإذا لم تظهر لعبتك، أضفها يدويا وستشرح لك الأداة طريقة إيجاد مجلدها.",

        ["Filter_All"] = "الكل",
        ["Filter_AllDrives"] = "كل الأقراص",
        ["Library_Count"] = "{0} لعبة",
        ["Library_NoResults"] = "لا توجد لعبة تطابق البحث. إذا كانت لعبتك مثبتة ولم تظهر، أضفها يدويا.",
        ["Card_Installed"] = "مثبت",
        ["Card_AntiCheat"] = "مانع غش",
        ["Card_AntiCheat_Tip"] = "هذه اللعبة فيها مانع غش. استعمل HelixSR فيها بدون إنترنت فقط، لأن تعديل ملفاتها قد يسبب حظر حسابك.",
        ["Card_NoUpscaler"] = "لا يوجد مُكبّر",
        ["Card_NoUpscaler_Tip"] = "لم نجد DLSS أو FSR أو XeSS في ملفات اللعبة. HelixSR يحتاج لعبة فيها واحد منها. (بعض الألعاب تدمج FSR داخل ملفها فلا يظهر هنا.)",
        ["Status_Scan_Platform"] = "جار البحث في {0}...",
        ["Status_Scan_Found"] = "{0}: وُجدت {1} لعبة",
        ["Status_Scan_Failed"] = "تعذر البحث في {0}: {1}",
        ["Status_Scan_Inspect"] = "جار فحص {0} ({1} من {2})",
        ["Status_Scan_Done"] = "انتهى البحث: وُجدت {0} لعبة",
        ["Status_Game_Selected"] = "{0}: صفحة اللعبة تُضاف في مرحلة قادمة",
        ["Filter_Manual"] = "مضافة يدويا",
        ["Add_Title"] = "إضافة لعبة يدويا",
        ["Add_Subtitle"] = "إذا لم تجد الأداة لعبتك، اختر مجلدها بنفسك. هذه الخطوات تشرح لك أين تجده.",
        ["Add_Step1"] = "١. أين أجد مجلد لعبتي؟",
        ["Add_Guide_OtherTab"] = "أخرى",
        ["Add_Guide_Steam"] = "١. افتح Steam واذهب إلى Library (المكتبة).\n٢. اضغط بالزر الأيمن على اسم اللعبة.\n٣. اختر Manage، ثم Browse local files.\n٤. سيفتح مجلد اللعبة. هذا هو المجلد الذي تختاره في الخطوة التالية.\nعادة يكون مثل: D:\\SteamLibrary\\steamapps\\common\\اسم اللعبة",
        ["Add_Guide_Epic"] = "١. افتح Epic Games Launcher واذهب إلى Library (المكتبة).\n٢. اضغط على النقاط الثلاث (...) تحت اللعبة.\n٣. اختر Manage.\n٤. بجانب Installation اضغط أيقونة المجلد، فيفتح مجلد اللعبة.\nعادة يكون مثل: C:\\Program Files\\Epic Games\\اسم اللعبة",
        ["Add_Guide_GOG"] = "١. افتح GOG Galaxy واضغط على اللعبة.\n٢. اضغط أيقونة الإعدادات بجانب زر Play.\n٣. اختر Manage installation، ثم Show folder.\n٤. سيفتح مجلد اللعبة.\nعادة يكون مثل: C:\\Program Files (x86)\\GOG Galaxy\\Games\\اسم اللعبة",
        ["Add_Guide_Xbox"] = "١. افتح تطبيق Xbox على الحاسوب.\n٢. اضغط بالزر الأيمن على اللعبة، ثم Manage.\n٣. افتح تبويب Files، ثم اضغط Browse.\n٤. سيفتح مجلد اللعبة.\nعادة يكون مثل: D:\\XboxGames\\اسم اللعبة\\Content",
        ["Add_Guide_Other"] = "لعبة من مكان آخر (مثبتة بنفسك أو من متجر آخر):\n١. اذهب إلى اختصار اللعبة على سطح المكتب أو في قائمة ابدأ.\n٢. اضغط عليه بالزر الأيمن، ثم Open file location (فتح موقع الملف).\n٣. المجلد الذي يفتح هو مجلد اللعبة.",
        ["Add_Tip"] = "لا تقلق إذا اخترت المجلد الرئيسي للعبة: الأداة تبحث داخله عن ملف التشغيل الصحيح تلقائيا (مثلا Binaries\\Win64 في ألعاب Unreal). المهم ألا تختار مجلدا فيه ألعاب كثيرة مثل common.",
        ["Add_Step2"] = "٢. اختر مجلد اللعبة",
        ["Add_FolderPlaceholder"] = "لم يتم اختيار مجلد بعد",
        ["Add_Browse"] = "اختيار المجلد",
        ["Add_DropHint"] = "أو اسحب مجلد اللعبة (أو ملف تشغيلها exe) وأفلته فوق هذه النافذة.",
        ["Add_Step3"] = "٣. ماذا وجدت الأداة",
        ["Add_Name"] = "اسم اللعبة (يمكنك تعديله)",
        ["Add_TooBroad"] = "هذا المجلد يحتوي ألعابا كثيرة أو هو قرص كامل. افتحه واختر مجلد اللعبة نفسها.",
        ["Add_AlreadyIn"] = "هذه اللعبة موجودة في المكتبة باسم: {0}",
        ["Add_Checking"] = "جار فحص مجلد {0}...",
        ["Add_NoExe"] = "لم نجد ملف تشغيل اللعبة (exe) في هذا المجلد. تأكد أنك اخترت مجلد اللعبة نفسه، وراجع الخطوات في الأعلى.",
        ["Add_ExeFound"] = "وجدنا ملف تشغيل اللعبة: {0}",
        ["Add_ExeDir"] = "ملفات HelixSR ستوضع بجانبه في: {0}",
        ["Add_HasDlss"] = "اللعبة تدعم DLSS (النسخة {0})",
        ["Add_HasFsr"] = "اللعبة تدعم FSR",
        ["Add_HasXess"] = "اللعبة تدعم XeSS",
        ["Add_HelixFound"] = "HelixSR مثبت في هذه اللعبة من قبل.",
        ["Add_Ready"] = "{0} جاهزة للإضافة",
        ["Add_Added"] = "تمت إضافة {0} إلى المكتبة",
        ["Add_Confirm"] = "إضافة إلى المكتبة",
        ["Add_Cancel"] = "إلغاء",
        ["Helix_NotReady_Title"] = "HelixSR غير جاهز بعد",
        ["Helix_NotReady_Text"] = "لتثبيت HelixSR في ألعابك، تحمّله الأداة من صفحته الرسمية وتبني شبكته على جهازك. هذا يحدث مرة واحدة فقط ويأخذ بضع دقائق.",
        ["Helix_NotBuilt_Title"] = "HelixSR {0} محمّل، لكن شبكته لم تُبنَ بعد",
        ["Helix_NotBuilt_Text"] = "اضغط \"بناء الشبكة\" فتفتح نافذة إعداد HelixSR وتبني الشبكة على جهازك.",
        ["Helix_Building_Title"] = "نافذة إعداد HelixSR مفتوحة الآن",
        ["Helix_Steps"] = "أجب في تلك النافذة السوداء هكذا:\n١. عند \"Build Preset K too?\" اضغط Enter (يعني لا). أو اكتب y ثم Enter إذا أردت Preset K أيضا: صورته أوضح، لكن بناؤه أطول، وهو ثقيل على الكروت القديمة مثل GTX 10.\n٢. عند \"Download it now?\" اضغط Enter (يعني نعم). هذا يحمّل ملف DLSS الرسمي من NVIDIA بموافقتك.\n٣. انتظر حتى ينتهي البناء (من 3 إلى 10 دقائق حسب كرتك).\n٤. عند قائمة الألعاب اضغط Enter على سطر فارغ. أداتنا هي التي تثبّت الألعاب.\nالأداة تراقب النافذة وتخبرك هنا عندما يجهز كل شيء.",
        ["Helix_Ready_Title"] = "HelixSR {0} جاهز",
        ["Helix_PresetK_Yes"] = "Model E مبني ✓   Preset K مبني ✓",
        ["Helix_PresetK_No"] = "Model E مبني ✓   Preset K غير مبني (أعد تشغيل الإعداد واكتب y إذا أردته)",
        ["Helix_Prepare"] = "تجهيز HelixSR",
        ["Helix_Build"] = "بناء الشبكة",
        ["Helix_Rebuild"] = "إعادة تشغيل الإعداد",
        ["Helix_UseExisting"] = "لدي نسخة جاهزة",
        ["Helix_OpenFolder"] = "فتح المجلد",
        ["Helix_Checking"] = "جار البحث عن آخر نسخة من HelixSR على صفحته الرسمية...",
        ["Helix_Latest"] = "آخر نسخة: HelixSR {0}",
        ["Helix_Downloading"] = "جار تحميل {0}... {1}%",
        ["Helix_Downloaded"] = "تم التحميل",
        ["Helix_Extracting"] = "جار فك الملفات...",
        ["Helix_Extracted"] = "ملفات HelixSR {0} جاهزة",
        ["Helix_AlreadyHave"] = "HelixSR {0} موجود عندك من قبل",
        ["Helix_SetupStarted"] = "تم فتح نافذة إعداد HelixSR. اتبع الخطوات المكتوبة في المكتبة.",
        ["Helix_BuiltCloseWindow"] = "تم بناء الشبكة ✓ في نافذة HelixSR، اضغط Enter على سطر فارغ عند قائمة الألعاب لتنتهي.",
        ["Helix_Ready"] = "HelixSR {0} جاهز ✓",
        ["Helix_NotBuilt"] = "أُغلقت نافذة الإعداد لكن الشبكة لم تُبنَ. أعد المحاولة، وإذا تكرر الخطأ أرسل تقريرا.",
        ["Helix_NoRelease"] = "لم نجد ملف HelixSR في آخر إصدار على صفحته الرسمية.",
        ["Helix_DownloadFailed"] = "فشل تحميل HelixSR: {0}",
        ["Helix_InvalidFolder"] = "هذا المجلد ليس مجلد HelixSR. اختر المجلد الذي فيه helixsr-setup.bat (مثلا HelixSR-3.4.1).",
        ["Helix_UsingFolder"] = "تم اختيار HelixSR من: {0}",
        ["Helix_ExistingNotBuilt"] = "هذه النسخة لم تُبنَ شبكتها بعد. اضغط \"بناء الشبكة\".",
        ["Helix_PickFolder"] = "اختر مجلد HelixSR (الذي فيه helixsr-setup.bat)",
        ["Settings_Title"] = "الإعدادات",
        ["Settings_General"] = "عام",
        ["Settings_Language"] = "لغة الواجهة",
        ["Settings_Folders"] = "المجلدات",
        ["Settings_ToolsFolder"] = "مجلد ملفات HelixSR",
        ["Settings_ToolsFolder_Hint"] = "هنا تحفظ الأداة ملفات HelixSR بعد تحميلها من صفحتها الرسمية، والشبكة التي تُبنى على جهازك.",
        ["Settings_Browse"] = "اختيار...",
        ["Settings_Open"] = "فتح",
        ["Settings_Updates"] = "التحديثات",
        ["Settings_CheckUpdates"] = "البحث عن تحديثات عند تشغيل الأداة",
        ["Settings_Logs"] = "السجلات",
        ["Settings_Logs_Hint"] = "كل ما تفعله الأداة يُكتب في ملف سجل. إذا ظهرت مشكلة، أرسل هذا الملف.",

        ["About_Title"] = "حول الأداة",
        ["About_Version"] = "النسخة {0}",
        ["About_Desc"] = "GIGA Bench أداة مجانية من قناة GIGA PC: تثبّت HelixSR في ألعابك بسهولة، وتحفظ نسخة من ملفات اللعبة، وتقيس الأداء لتختار لك أفضل إعداد.",
        ["About_Credits"] = "الشكر والمصادر",
        ["About_HelixSR"] = "HelixSR من صنع المطوّر lonewolf0622. أداتنا تحمّله من صفحته الرسمية كما هو، ولا تعدّله ولا توزّع ملفاته.",
        ["About_Scaler"] = "HelixSR Scaler مبني على OptiScaler، وهو مشروع مفتوح المصدر برخصة GPL-3.0.",
        ["About_NVIDIA"] = "DLSS علامة تجارية لشركة NVIDIA. ملف NVIDIA يُحمّل من مصدره الرسمي بعد موافقتك، والشبكة تُبنى على جهازك فقط ولا تُشارك.",
        ["About_Disclaimer"] = "GIGA Bench أداة مستقلة، وليست تابعة لـ NVIDIA أو AMD أو لمطوّر HelixSR.",
        ["About_Link_HelixSR"] = "صفحة HelixSR الرسمية",
        ["About_Link_Scaler"] = "صفحة HelixSR Scaler",

        ["Log_Show"] = "السجل",
        ["Log_Title"] = "سجل الأداة",
        ["Log_OpenFolder"] = "فتح مجلد السجلات",
        ["Log_Clear"] = "مسح",

        ["Status_Ready"] = "الأداة جاهزة",
        ["Status_Started"] = "تم تشغيل GIGA Bench النسخة {0}",
        ["Status_Scan_Start"] = "جار البحث عن الألعاب...",
        ["Status_Scan_Soon"] = "البحث عن الألعاب سيُضاف في التحديث القادم",
        ["Status_Manual_Soon"] = "الإضافة اليدوية ستُضاف في تحديث قادم",
        ["Status_LangChanged"] = "تم تغيير اللغة إلى العربية",
        ["Status_SettingsSaved"] = "تم حفظ الإعدادات",
        ["Status_FolderSet"] = "تم اختيار المجلد: {0}",
        ["Status_Error"] = "حدث خطأ: {0}",
        ["Status_SaveFailed"] = "تعذر حفظ الإعدادات: {0}",
        ["Error_Title"] = "خطأ",
    };

    private static readonly Dictionary<string, string> En = new()
    {
        ["App_Subtitle"] = "Install, tune and benchmark HelixSR",
        ["Nav_Library"] = "Game Library",
        ["Nav_Settings"] = "Settings",
        ["Nav_About"] = "About",
        ["Lang_Switch"] = "العربية",

        ["Library_Title"] = "Game Library",
        ["Library_Subtitle"] = "Your Steam, Epic, GOG and Xbox games in one place",
        ["Library_Search_Placeholder"] = "Search for a game...",
        ["Library_Scan"] = "Scan for games",
        ["Library_AddManual"] = "Add game manually",
        ["Library_Empty_Title"] = "No scan yet",
        ["Library_Empty_Text"] = "Press \"Scan for games\" and the tool will find your installed games. If your game does not show up, add it manually and the tool will show you how to find its folder.",

        ["Filter_All"] = "All",
        ["Filter_AllDrives"] = "All drives",
        ["Library_Count"] = "{0} games",
        ["Library_NoResults"] = "No game matches your search. If your game is installed but missing, add it manually.",
        ["Card_Installed"] = "Installed",
        ["Card_AntiCheat"] = "Anti-cheat",
        ["Card_AntiCheat_Tip"] = "This game has anti-cheat. Use HelixSR in it offline only: modified game files can get your account banned.",
        ["Card_NoUpscaler"] = "No upscaler",
        ["Card_NoUpscaler_Tip"] = "No DLSS, FSR or XeSS found in the game files. HelixSR needs a game with one of them. (Some games build FSR into their exe, so it does not show here.)",
        ["Status_Scan_Platform"] = "Scanning {0}...",
        ["Status_Scan_Found"] = "{0}: {1} games found",
        ["Status_Scan_Failed"] = "Could not scan {0}: {1}",
        ["Status_Scan_Inspect"] = "Checking {0} ({1} of {2})",
        ["Status_Scan_Done"] = "Scan finished: {0} games found",
        ["Status_Game_Selected"] = "{0}: the game page arrives in a coming stage",
        ["Filter_Manual"] = "Added manually",
        ["Add_Title"] = "Add a game manually",
        ["Add_Subtitle"] = "If the tool did not find your game, choose its folder yourself. These steps show you where it is.",
        ["Add_Step1"] = "1. Where is my game folder?",
        ["Add_Guide_OtherTab"] = "Other",
        ["Add_Guide_Steam"] = "1. Open Steam and go to Library.\n2. Right-click the game.\n3. Choose Manage, then Browse local files.\n4. The game folder opens. Choose this folder in the next step.\nUsually like: D:\\SteamLibrary\\steamapps\\common\\Game name",
        ["Add_Guide_Epic"] = "1. Open the Epic Games Launcher and go to Library.\n2. Click the three dots (...) under the game.\n3. Choose Manage.\n4. Next to Installation, click the folder icon to open the game folder.\nUsually like: C:\\Program Files\\Epic Games\\Game name",
        ["Add_Guide_GOG"] = "1. Open GOG Galaxy and click the game.\n2. Click the settings icon next to Play.\n3. Choose Manage installation, then Show folder.\n4. The game folder opens.\nUsually like: C:\\Program Files (x86)\\GOG Galaxy\\Games\\Game name",
        ["Add_Guide_Xbox"] = "1. Open the Xbox app on your PC.\n2. Right-click the game, then Manage.\n3. Open the Files tab, then click Browse.\n4. The game folder opens.\nUsually like: D:\\XboxGames\\Game name\\Content",
        ["Add_Guide_Other"] = "A game from somewhere else (installed by you or another store):\n1. Find the game's shortcut on the desktop or in the Start menu.\n2. Right-click it, then Open file location.\n3. The folder that opens is the game folder.",
        ["Add_Tip"] = "Don't worry if you choose the game's main folder: the tool finds the right exe inside it by itself (e.g. Binaries\\Win64 in Unreal games). Just don't choose a folder with many games, like common.",
        ["Add_Step2"] = "2. Choose the game folder",
        ["Add_FolderPlaceholder"] = "No folder chosen yet",
        ["Add_Browse"] = "Choose folder",
        ["Add_DropHint"] = "Or drag the game folder (or its exe) and drop it on this window.",
        ["Add_Step3"] = "3. What the tool found",
        ["Add_Name"] = "Game name (you can edit it)",
        ["Add_TooBroad"] = "This folder holds many games or is a whole drive. Open it and choose the game's own folder.",
        ["Add_AlreadyIn"] = "This game is already in the library as: {0}",
        ["Add_Checking"] = "Checking folder {0}...",
        ["Add_NoExe"] = "No game exe was found in this folder. Make sure you chose the game's own folder, and check the steps above.",
        ["Add_ExeFound"] = "Game exe found: {0}",
        ["Add_ExeDir"] = "HelixSR files will go next to it in: {0}",
        ["Add_HasDlss"] = "The game supports DLSS (version {0})",
        ["Add_HasFsr"] = "The game supports FSR",
        ["Add_HasXess"] = "The game supports XeSS",
        ["Add_HelixFound"] = "HelixSR is already installed in this game.",
        ["Add_Ready"] = "{0} is ready to add",
        ["Add_Added"] = "{0} added to the library",
        ["Add_Confirm"] = "Add to library",
        ["Add_Cancel"] = "Cancel",
        ["Helix_NotReady_Title"] = "HelixSR is not ready yet",
        ["Helix_NotReady_Text"] = "To install HelixSR into your games, the tool downloads it from its official page and builds its network on your PC. This happens once and takes a few minutes.",
        ["Helix_NotBuilt_Title"] = "HelixSR {0} is downloaded, but its network is not built yet",
        ["Helix_NotBuilt_Text"] = "Press \"Build network\" to open HelixSR's setup window and build the network on your PC.",
        ["Helix_Building_Title"] = "HelixSR's setup window is open",
        ["Helix_Steps"] = "Answer in that black window like this:\n1. At \"Build Preset K too?\" press Enter (no). Or type y and Enter if you also want Preset K: sharper, but it takes longer to build and is heavy on old cards like GTX 10.\n2. At \"Download it now?\" press Enter (yes). This downloads NVIDIA's official DLSS file with your consent.\n3. Wait for the build to finish (3 to 10 minutes depending on your GPU).\n4. At the game list press Enter on an empty line. GIGA Bench installs the games.\nThe tool watches the window and tells you here when everything is ready.",
        ["Helix_Ready_Title"] = "HelixSR {0} is ready",
        ["Helix_PresetK_Yes"] = "Model E built ✓   Preset K built ✓",
        ["Helix_PresetK_No"] = "Model E built ✓   Preset K not built (run the setup again and type y if you want it)",
        ["Helix_Prepare"] = "Set up HelixSR",
        ["Helix_Build"] = "Build network",
        ["Helix_Rebuild"] = "Run setup again",
        ["Helix_UseExisting"] = "I already have it",
        ["Helix_OpenFolder"] = "Open folder",
        ["Helix_Checking"] = "Looking for the latest HelixSR on its official page...",
        ["Helix_Latest"] = "Latest version: HelixSR {0}",
        ["Helix_Downloading"] = "Downloading {0}... {1}%",
        ["Helix_Downloaded"] = "Download finished",
        ["Helix_Extracting"] = "Extracting files...",
        ["Helix_Extracted"] = "HelixSR {0} files ready",
        ["Helix_AlreadyHave"] = "You already have HelixSR {0}",
        ["Helix_SetupStarted"] = "HelixSR's setup window is open. Follow the steps shown in the library.",
        ["Helix_BuiltCloseWindow"] = "Network built ✓ In HelixSR's window, press Enter on an empty line at the game list to finish.",
        ["Helix_Ready"] = "HelixSR {0} is ready ✓",
        ["Helix_NotBuilt"] = "The setup window closed but the network was not built. Try again, and send a report if it keeps failing.",
        ["Helix_NoRelease"] = "No HelixSR file found in the latest release on its official page.",
        ["Helix_DownloadFailed"] = "HelixSR download failed: {0}",
        ["Helix_InvalidFolder"] = "This is not a HelixSR folder. Choose the folder with helixsr-setup.bat (e.g. HelixSR-3.4.1).",
        ["Helix_UsingFolder"] = "Using HelixSR from: {0}",
        ["Helix_ExistingNotBuilt"] = "This copy's network is not built yet. Press \"Build network\".",
        ["Helix_PickFolder"] = "Choose the HelixSR folder (the one with helixsr-setup.bat)",
        ["Settings_Title"] = "Settings",
        ["Settings_General"] = "General",
        ["Settings_Language"] = "Interface language",
        ["Settings_Folders"] = "Folders",
        ["Settings_ToolsFolder"] = "HelixSR files folder",
        ["Settings_ToolsFolder_Hint"] = "The tool keeps HelixSR here after downloading it from its official page, together with the network built on your PC.",
        ["Settings_Browse"] = "Browse...",
        ["Settings_Open"] = "Open",
        ["Settings_Updates"] = "Updates",
        ["Settings_CheckUpdates"] = "Check for updates when the tool starts",
        ["Settings_Logs"] = "Logs",
        ["Settings_Logs_Hint"] = "Everything the tool does is written to a log file. If something goes wrong, send this file.",

        ["About_Title"] = "About",
        ["About_Version"] = "Version {0}",
        ["About_Desc"] = "GIGA Bench is a free tool from the GIGA PC channel: it installs HelixSR into your games, backs up the game files, and benchmarks settings to pick the best one for you.",
        ["About_Credits"] = "Credits",
        ["About_HelixSR"] = "HelixSR is made by lonewolf0622. GIGA Bench downloads it unchanged from its official page and never modifies or redistributes its files.",
        ["About_Scaler"] = "HelixSR Scaler is based on OptiScaler, an open-source project under GPL-3.0.",
        ["About_NVIDIA"] = "DLSS is a trademark of NVIDIA. The NVIDIA file is downloaded from its official source after your consent, and the network is built on your PC only and never shared.",
        ["About_Disclaimer"] = "GIGA Bench is an independent tool, not affiliated with NVIDIA, AMD or the HelixSR developer.",
        ["About_Link_HelixSR"] = "Official HelixSR page",
        ["About_Link_Scaler"] = "HelixSR Scaler page",

        ["Log_Show"] = "Log",
        ["Log_Title"] = "Tool log",
        ["Log_OpenFolder"] = "Open logs folder",
        ["Log_Clear"] = "Clear",

        ["Status_Ready"] = "Ready",
        ["Status_Started"] = "GIGA Bench {0} started",
        ["Status_Scan_Start"] = "Scanning for games...",
        ["Status_Scan_Soon"] = "Game scanning arrives in the next update",
        ["Status_Manual_Soon"] = "Manual add arrives in a coming update",
        ["Status_LangChanged"] = "Language changed to English",
        ["Status_SettingsSaved"] = "Settings saved",
        ["Status_FolderSet"] = "Folder selected: {0}",
        ["Status_Error"] = "Error: {0}",
        ["Status_SaveFailed"] = "Could not save settings: {0}",
        ["Error_Title"] = "Error",
    };

    public static Loc Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    private string _language = "ar";

    public string Language
    {
        get => _language;
        set
        {
            var v = value == "en" ? "en" : "ar";
            if (_language == v) return;
            _language = v;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FlowDirection)));
        }
    }

    public FlowDirection FlowDirection =>
        _language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    public string this[string key] => Get(key);

    public string Get(string key)
    {
        var dict = _language == "ar" ? Ar : En;
        if (dict.TryGetValue(key, out var v)) return v;
        return En.TryGetValue(key, out var e) ? e : key;
    }

    public string Format(string key, params object[] args) => string.Format(Get(key), args);
}
