using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MHWildsChat.Views
{
    public partial class RegionSelectorWindow : Window
    {
        private Point _startPoint;
        private Rectangle? _selectionRectangle;
        private bool _isDragging;
        private int _gameWindowX;
        private int _gameWindowY;
        private int _gameWindowWidth;
        private int _gameWindowHeight;

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public int SelectedX { get; private set; }
        public int SelectedY { get; private set; }
        public int SelectedWidth { get; private set; }
        public int SelectedHeight { get; private set; }

        public RegionSelectorWindow(Process? gameProcess = null)
        {
            InitializeComponent();

            // ゲームウィンドウの位置とサイズを取得
            if (gameProcess != null && gameProcess.MainWindowHandle != IntPtr.Zero)
            {
                if (GetWindowRect(gameProcess.MainWindowHandle, out RECT rect))
                {
                    _gameWindowX = rect.Left;
                    _gameWindowY = rect.Top;
                    _gameWindowWidth = rect.Right - rect.Left;
                    _gameWindowHeight = rect.Bottom - rect.Top;

                    // ウィンドウをゲームウィンドウの位置とサイズに合わせる
                    Left = _gameWindowX;
                    Top = _gameWindowY;
                    Width = _gameWindowWidth;
                    Height = _gameWindowHeight;
                }
            }
            else
            {
                // ゲームプロセスが指定されていない場合は画面全体
                WindowState = WindowState.Maximized;
            }

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            Background = new SolidColorBrush(Color.FromArgb(50, 0, 0, 0));
            AllowsTransparency = true;

            // マウスイベントハンドラー
            MouseLeftButtonDown += OnMouseLeftButtonDown;
            MouseMove += OnMouseMove;
            MouseLeftButtonUp += OnMouseLeftButtonUp;
            KeyDown += OnKeyDown;

            Cursor = Cursors.Cross;
        }

        private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _startPoint = e.GetPosition(this);
            _isDragging = true;

            // 既存の矩形があれば削除
            if (_selectionRectangle != null)
            {
                SelectionCanvas.Children.Remove(_selectionRectangle);
            }

            // 新しい矩形を作成
            _selectionRectangle = new Rectangle
            {
                Stroke = Brushes.Red,
                StrokeThickness = 3,
                Fill = new SolidColorBrush(Color.FromArgb(30, 255, 0, 0))
            };

            SelectionCanvas.Children.Add(_selectionRectangle);
            Canvas.SetLeft(_selectionRectangle, _startPoint.X);
            Canvas.SetTop(_selectionRectangle, _startPoint.Y);
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging || _selectionRectangle == null)
                return;

            var currentPoint = e.GetPosition(this);

            var x = Math.Min(_startPoint.X, currentPoint.X);
            var y = Math.Min(_startPoint.Y, currentPoint.Y);
            var width = Math.Abs(currentPoint.X - _startPoint.X);
            var height = Math.Abs(currentPoint.Y - _startPoint.Y);

            Canvas.SetLeft(_selectionRectangle, x);
            Canvas.SetTop(_selectionRectangle, y);
            _selectionRectangle.Width = width;
            _selectionRectangle.Height = height;

            // 座標情報を表示（ゲームウィンドウからの相対座標 + 絶対座標）
            int absoluteX = (int)x + _gameWindowX;
            int absoluteY = (int)y + _gameWindowY;
            CoordinateText.Text = $"X: {absoluteX}, Y: {absoluteY}, Width: {(int)width}, Height: {(int)height}";
        }

        private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging || _selectionRectangle == null)
                return;

            _isDragging = false;

            var currentPoint = e.GetPosition(this);

            var relativeX = (int)Math.Min(_startPoint.X, currentPoint.X);
            var relativeY = (int)Math.Min(_startPoint.Y, currentPoint.Y);
            
            // 画面全体での絶対座標として返す（ScreenCaptureService用）
            SelectedX = relativeX + _gameWindowX;
            SelectedY = relativeY + _gameWindowY;
            SelectedWidth = (int)Math.Abs(currentPoint.X - _startPoint.X);
            SelectedHeight = (int)Math.Abs(currentPoint.Y - _startPoint.Y);

            System.Diagnostics.Debug.WriteLine($"=== 領域選択完了 ===");
            System.Diagnostics.Debug.WriteLine($"ゲームウィンドウ位置: WindowX={_gameWindowX}, WindowY={_gameWindowY}");
            System.Diagnostics.Debug.WriteLine($"ゲームウィンドウ内相対座標: relativeX={relativeX}, relativeY={relativeY}");
            System.Diagnostics.Debug.WriteLine($"画面全体での絶対座標: SelectedX={SelectedX}, SelectedY={SelectedY}");
            System.Diagnostics.Debug.WriteLine($"サイズ: Width={SelectedWidth}, Height={SelectedHeight}");

            // 選択が有効な場合のみ結果を返す
            if (SelectedWidth > 10 && SelectedHeight > 10)
            {
                DialogResult = true;
                Close();
            }
            else
            {
                // 小さすぎる選択は無効
                if (_selectionRectangle != null)
                {
                    SelectionCanvas.Children.Remove(_selectionRectangle);
                }
                CoordinateText.Text = "Drag to select chat region (ESC to cancel)";
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                Close();
            }
        }
    }
}
