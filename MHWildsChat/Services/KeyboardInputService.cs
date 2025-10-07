using System.Runtime.InteropServices;
using System.Windows.Input;
using WindowsInput;
using WindowsInput.Events;

namespace MHWildsChat.Services
{
    public interface IKeyboardInputService
    {
        Task SendText(string text);
        //void PressEnter();
        void SetGameWindowHandle(IntPtr handle);
        //void PressChatKey(); // チャット開始キーを押す
    }

    public class KeyboardInputService : IKeyboardInputService
    {
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr processId);

        private IntPtr _gameWindowHandle = IntPtr.Zero;

        public KeyboardInputService()
        {
        }

        public void SetGameWindowHandle(IntPtr handle)
        {
            _gameWindowHandle = handle;
            System.Diagnostics.Debug.WriteLine($"ゲームウィンドウハンドルを設定: {handle}");
        }

        private bool FocusGameWindow()
        {
            if (_gameWindowHandle == IntPtr.Zero)
            {
                System.Diagnostics.Debug.WriteLine("ゲームウィンドウハンドルが設定されていません");
                return false;
            }

            try
            {
                // 現在のフォアグラウンドウィンドウを取得
                IntPtr foregroundWindow = GetForegroundWindow();
                
                System.Diagnostics.Debug.WriteLine($"現在のフォアグラウンドウィンドウ: {foregroundWindow}, ゲームウィンドウ: {_gameWindowHandle}");
                
                // すでにゲームウィンドウがフォーカスされている場合
                if (foregroundWindow == _gameWindowHandle)
                {
                    System.Diagnostics.Debug.WriteLine("既にゲームウィンドウがフォーカスされています");
                    return true;
                }

                // スレッドをアタッチしてフォーカスを強制的に移動
                uint currentThreadId = GetCurrentThreadId();
                uint targetThreadId = GetWindowThreadProcessId(_gameWindowHandle, IntPtr.Zero);

                System.Diagnostics.Debug.WriteLine($"スレッドID - 現在: {currentThreadId}, ターゲット: {targetThreadId}");

                if (currentThreadId != targetThreadId)
                {
                    AttachThreadInput(currentThreadId, targetThreadId, true);
                    bool result = SetForegroundWindow(_gameWindowHandle);
                    AttachThreadInput(currentThreadId, targetThreadId, false);
                    
                    System.Diagnostics.Debug.WriteLine($"SetForegroundWindow結果: {result}");
                }
                else
                {
                    bool result = SetForegroundWindow(_gameWindowHandle);
                    System.Diagnostics.Debug.WriteLine($"SetForegroundWindow結果: {result}");
                }

                // フォーカスが移るまで少し待機
                Thread.Sleep(200);
                
                // フォーカスが移ったか確認
                IntPtr newForeground = GetForegroundWindow();
                bool success = newForeground == _gameWindowHandle;
                System.Diagnostics.Debug.WriteLine($"フォーカス移動結果: {success} (新しいフォアグラウンド: {newForeground})");
                
                return success;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"FocusGameWindow例外: {ex.Message}");
                return false;
            }
        }

        public async Task SendText(string text)
        {
            // ゲームウィンドウにフォーカスを移す
            if (!FocusGameWindow())
            {
                throw new InvalidOperationException("ゲームウィンドウにフォーカスを移せませんでした。先にゲームプロセスを検出してください。");
            }

            System.Diagnostics.Debug.WriteLine($"WindowsInput - テキスト送信開始: {text}");

            try
            {
                // WindowsInputを使用してテキストを送信
                await WindowsInput.Simulate.Events()
                                           .Click(KeyCode.Enter).Wait(500)
                                           .Click(text).Wait(500)
                                           .Click(KeyCode.Enter)
                                           .Invoke();


                System.Diagnostics.Debug.WriteLine($"WindowsInput - テキスト送信完了: {text}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"WindowsInput - テキスト送信エラー: {ex.Message}");
                throw;
            }
        }

        //public void PressEnter()
        //{
        //    // ゲームウィンドウにフォーカスを移す
        //    if (!FocusGameWindow())
        //    {
        //        System.Diagnostics.Debug.WriteLine("ゲームウィンドウへのフォーカス移動に失敗");
        //        return;
        //    }

        //    System.Diagnostics.Debug.WriteLine("WindowsInput - Enterキーを送信");

        //    try
        //    {
        //        // WindowsInputを使用してEnterキーを送信
        //        _inputSimulator.Keyboard.KeyPress(WindowsInput.Native.VirtualKeyCode.RETURN);
                
        //        System.Diagnostics.Debug.WriteLine("WindowsInput - Enterキー送信完了");
        //    }
        //    catch (Exception ex)
        //    {
        //        System.Diagnostics.Debug.WriteLine($"WindowsInput - Enterキー送信エラー: {ex.Message}");
        //    }
        //}

        //public void PressChatKey()
        //{
        //    // ゲームウィンドウにフォーカスを移す
        //    if (!FocusGameWindow())
        //    {
        //        System.Diagnostics.Debug.WriteLine("ゲームウィンドウへのフォーカス移動に失敗");
        //        return;
        //    }

        //    System.Diagnostics.Debug.WriteLine("WindowsInput - チャットキー（Enter）を送信");

        //    try
        //    {
        //        // WindowsInputを使用してEnterキーを送信
        //        _inputSimulator.Keyboard.KeyPress(WindowsInput.Native.VirtualKeyCode.RETURN);
                
        //        System.Diagnostics.Debug.WriteLine("WindowsInput - チャットキー送信完了");
        //    }
        //    catch (Exception ex)
        //    {
        //        System.Diagnostics.Debug.WriteLine($"WindowsInput - チャットキー送信エラー: {ex.Message}");
        //    }
        //}
    }
}
