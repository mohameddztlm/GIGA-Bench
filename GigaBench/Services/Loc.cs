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
