// Every text of the program in English and in Russian.
using System.Globalization;

namespace LayoutFix
{
    static class Texts
    {
        public static bool Russian = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" || CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "ru";
        static string T(string en, string ru) { return Russian ? ru : en; }
        public static string On { get { return T("Switched on", "Включено"); } }
        public static string Automatic { get { return T("Repair by itself", "Исправлять самой"); } }
        public static string Start { get { return T("Start with Windows", "Запускать вместе с Windows"); } }
        public static string Silent { get { return T("Programs where it stays silent...", "Программы, где она молчит..."); } }
        public static string Exceptions { get { return T("Words to leave alone...", "Слова, которые не трогать..."); } }
        public static string About { get { return T("About", "О программе"); } }
        public static string Exit { get { return T("Exit", "Выход"); } }
        public static string TipOn { get { return T("LayoutFix: works. Pause key: undo or turn a word", "LayoutFix: работает. Pause: отменить или перевернуть"); } }
        public static string TipOff { get { return T("LayoutFix: off", "LayoutFix: выключено"); } }
        public static string Save { get { return T("Save", "Сохранить"); } }
        public static string Cancel { get { return T("Cancel", "Отмена"); } }
        public static string SilentHelp { get { return T("One program on a line, for example game.exe", "Одна программа на строке, например game.exe"); } }
        public static string ExceptionsHelp { get { return T("One word on a line, exactly as you type it. A word taken back with the Pause key is added here by itself.", "Одно слово на строке, ровно так, как вы его набираете. Слово, исправление которого вы отменили клавишей Pause, попадает сюда само."); } }
        public static string NoLayout { get { return T("LayoutFix needs both the Russian and the English (US) keyboard in the language settings of Windows.", "Для LayoutFix в настройках языка Windows нужны обе раскладки: русская и английская (США)."); } }
        public static string Hello { get { return T("Type as usual. The Pause key takes the last repair back.", "Печатайте как обычно. Клавиша Pause отменяет последнее исправление."); } }
        public static string AboutText
        {
            get
            {
                return T("LayoutFix " + Program.Version + "\n\nRepairs text typed in the wrong keyboard layout, Russian or English.\n\nPause key: takes the last repair back, or turns the last word by hand.\nClick on the icon: on and off.\n\nIt works offline. Typed text is never saved and never leaves the computer.\nOnly the settings and your exceptions are kept, in %APPDATA%\\LayoutFix.\n\nWord lists: FrequencyWords by Hermit Dave, CC BY-SA 4.0, from OpenSubtitles.",
                    "LayoutFix " + Program.Version + "\n\nИсправляет текст, набранный не в той раскладке, русской или английской.\n\nКлавиша Pause: отменяет последнее исправление или переворачивает последнее слово.\nЩелчок по значку: включить и выключить.\n\nРаботает без интернета. Набранный текст нигде не сохраняется и никуда не уходит.\nХранятся только настройки и ваши исключения, в папке %APPDATA%\\LayoutFix.\n\nСписки слов: FrequencyWords, автор Hermit Dave, CC BY-SA 4.0, по данным OpenSubtitles.");
            }
        }
        public static string[] All { get { return new[] { On, Automatic, Start, Silent, Exceptions, About, Exit, TipOn, TipOff, Save, Cancel, SilentHelp, ExceptionsHelp, NoLayout, Hello, AboutText }; } }
    }
}
