using System.Runtime.InteropServices;
using System.Text;

namespace MHWildsChat.Services
{
    public interface IKeyboardInputService
    {
        void SendText(string text);
        void PressEnter();
    }

    public class KeyboardInputService : IKeyboardInputService
    {
        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        private const uint KEYEVENTF_KEYDOWN = 0x0000;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const byte VK_RETURN = 0x0D;

        public void SendText(string text)
        {
            // クリップボードを使用してテキストを送信
            System.Windows.Clipboard.SetText(text);
            
            // Ctrl+V でペースト
            keybd_event(0x11, 0, KEYEVENTF_KEYDOWN, UIntPtr.Zero); // Ctrl down
            keybd_event(0x56, 0, KEYEVENTF_KEYDOWN, UIntPtr.Zero); // V down
            Thread.Sleep(50);
            keybd_event(0x56, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);   // V up
            keybd_event(0x11, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);   // Ctrl up
        }

        public void PressEnter()
        {
            keybd_event(VK_RETURN, 0, KEYEVENTF_KEYDOWN, UIntPtr.Zero);
            Thread.Sleep(50);
            keybd_event(VK_RETURN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }
    }
}
