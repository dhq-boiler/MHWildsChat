using System.Windows;
using System.Windows.Controls;
using MHWildsChat.ViewModels;

namespace MHWildsChat.Views
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            
            // Loadedイベントで設定を読み込み
            Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // ViewModelからAPIキーを読み込んでPasswordBoxに設定
            if (DataContext is MainWindowViewModel viewModel && !string.IsNullOrEmpty(viewModel.OpenAiApiKey))
            {
                ApiKeyBox.Password = viewModel.OpenAiApiKey;
            }
        }

        private void ApiKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainWindowViewModel viewModel && sender is PasswordBox passwordBox)
            {
                viewModel.OpenAiApiKey = passwordBox.Password;
            }
        }
    }
}