using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace AutoLangSwitcher
{
    static class Program
    {
        private static IntPtr _hookID = IntPtr.Zero;
        private static StringBuilder _wordBuffer = new StringBuilder();
        
        // خريطة تحويل الحروف (إنجليزي إلى عربي)
        private static readonly Dictionary<char, char> EnToAr = new Dictionary<char, char>
        {
            {'q','ض'}, {'w','ص'}, {'e','ث'}, {'r','ق'}, {'t','ف'}, {'y','غ'}, {'u','ع'}, {'i','ه'}, {'o','خ'}, {'p','ح'}, {'[','ج'}, {']','د'},
            {'a','ش'}, {'s','س'}, {'d','ي'}, {'f','ب'}, {'g','ل'}, {'h','ا'}, {'j','ت'}, {'k','ن'}, {'l','م'}, {';','ك'}, {'\'','ط'},
            {'z','ئ'}, {'x','ء'}, {'c','ؤ'}, {'v','ر'}, {'b','لا'}, {'n','ى'}, {'m','ة'}, {',','و'}, {'.','ز'}, {'/','ظ'}
        };

        // قاموس تجريبي مصغر (ستستبدله لاحقاً بملف نصي ضخم)
        private static readonly HashSet<string> ArabicWords = new HashSet<string> { "البيت", "السلام", "عليكم", "كيف", "حالك", "برنامج", "مرحبا" };
        private static readonly HashSet<string> EnglishWords = new HashSet<string> { "hello", "world", "test", "code", "windows", "keyboard" };

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            _hookID = SetHook(HookCallback);
            
            // تشغيل أيقونة بجانب الساعة في شريط المهام
            NotifyIcon trayIcon = new NotifyIcon()
            {
                Icon = System.Drawing.SystemIcons.Application,
                Text = "مبدل اللغة التلقائي يعمل",
                Visible = true
            };
            trayIcon.ContextMenuStrip = new ContextMenuStrip();
            trayIcon.ContextMenuStrip.Items.Add("خروج", null, (s, e) => { UnhookWindowsHookEx(_hookID); Application.Exit(); });

            Application.Run();
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)0x0100) // WM_KEYDOWN
            {
                int vkCode = Marshal.ReadInt32(lParam);
                Keys key = (Keys)vkCode;

                // تجاهل الاختصارات مثل Ctrl و Alt
                if ((Control.ModifierKeys & (Keys.Control | Keys.Alt)) != 0)
                {
                    _wordBuffer.Clear();
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }

                if (key == Keys.Space || key == Keys.Enter)
                {
                    ProcessWord();
                    _wordBuffer.Clear();
                }
                else if (key == Keys.Back && _wordBuffer.Length > 0)
                {
                    _wordBuffer.Remove(_wordBuffer.Length - 1, 1);
                }
                else if (key >= Keys.A && key <= Keys.Z || key == Keys.OemSemicolon || key == Keys.OemQuotes || key == Keys.Oemcomma || key == Keys.OemPeriod)
                {
                    // التقاط الحرف المطبوع بناءً على لغة الكيبورد الحالية
                    char pressedChar = GetCharFromKey(vkCode);
                    if (pressedChar != '\0') _wordBuffer.Append(pressedChar);
                }
            }
            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }

        private static void ProcessWord()
        {
            string typedWord = _wordBuffer.ToString().ToLower();
            if (typedWord.Length < 2) return;

            // التحقق مما إذا كانت الكلمة مكتوبة بالإنجليزية والمقصود عربي
            if (!EnglishWords.Contains(typedWord))
            {
                string convertedToAr = ConvertEnToAr(typedWord);
                if (ArabicWords.Contains(convertedToAr))
                {
                    ReplaceTextAndSwitchLanguage(typedWord.Length, convertedToAr, "00000401"); // 0401 رمز العربية
                }
            }
        }

        private static string ConvertEnToAr(string input)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in input)
            {
                sb.Append(EnToAr.ContainsKey(c) ? EnToAr[c] : c);
            }
            return sb.ToString();
        }

        private static void ReplaceTextAndSwitchLanguage(int lengthToDelete, string newText, string layoutId)
        {
            // 1. مسح الكلمة الخاطئة + المسافة
            for (int i = 0; i <= lengthToDelete; i++)
            {
                SendKeys.SendWait("{BACKSPACE}");
            }

            // 2. تبديل لغة الكيبورد في الويندوز
            IntPtr hkl = LoadKeyboardLayout(layoutId, 1);
            PostMessage(GetForegroundWindow(), 0x0050, IntPtr.Zero, hkl); // WM_INPUTLANGCHANGEREQUEST

            // 3. كتابة الكلمة الصحيحة + المسافة
            SendKeys.SendWait(newText + " ");
        }

        // --- دوال الربط مع نظام ويندوز (Win32 API) ---
        private static char GetCharFromKey(int vkCode)
        {
            byte[] keyboardState = new byte[256];
            GetKeyboardState(keyboardState);
            StringBuilder sb = new StringBuilder(2);
            int result = ToUnicode((uint)vkCode, 0, keyboardState, sb, sb.Capacity, 0);
            return result > 0 ? sb[0] : '\0';
        }

        private static IntPtr SetHook(LowLevelKeyboardProc proc)
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
                return SetWindowsHookEx(13, proc, GetModuleHandle(curModule.ModuleName), 0);
        }

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")] private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll")] private static extern int ToUnicode(uint wVirtKey, uint wScanCode, byte[] lpKeyState, [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags);
        [DllImport("user32.dll")] private static extern bool GetKeyboardState(byte[] lpKeyState);
        [DllImport("user32.dll")] private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint Flags);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    }
}
