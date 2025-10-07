using MHWildsChat.Views;
using System.Windows;
using MHWildsChat.ViewModels;
using MHWildsChat.Services;
using Prism;
using Prism.Ioc;
using Prism.Unity;
using Unity;

namespace MHWildsChat
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : PrismApplicationBase
    {
        protected override IContainerExtension CreateContainerExtension()
        {
            return new UnityContainerExtension();
        }

        protected override void RegisterTypes(IContainerRegistry containerRegistry)
        {
            // Services
            containerRegistry.RegisterSingleton<ISettingsService, SettingsService>();
            containerRegistry.RegisterSingleton<IProcessService, ProcessService>();
            containerRegistry.RegisterSingleton<IScreenCaptureService, ScreenCaptureService>();
            containerRegistry.RegisterSingleton<ITranslationService, OpenAiTranslationService>();
            containerRegistry.RegisterSingleton<IOcrService, TesseractOcrService>();
            containerRegistry.RegisterSingleton<ISpeechService, OpenAiSpeechService>();
            containerRegistry.RegisterSingleton<IVisionService, OpenAiVisionService>();
            containerRegistry.RegisterSingleton<IChatMonitorService, ChatMonitorService>();
            containerRegistry.RegisterSingleton<IKeyboardInputService, KeyboardInputService>();

            // Views and ViewModels
            containerRegistry.RegisterForNavigation<MainWindow, MainWindowViewModel>();
        }

        protected override Window CreateShell()
        {
            var window = Container.Resolve<MainWindow>();
            return window;
        }
    }
}
