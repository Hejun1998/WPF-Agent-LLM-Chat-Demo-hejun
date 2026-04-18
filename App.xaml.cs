using System.Configuration;
using System.Data;
using System.Windows;
using EmbeddedGPT.Windows.ChatDemo;

namespace EmbeddedGPT
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            
            // 直接启动 ChatDemo 窗口
            var chatDemoWindow = new ChatDemoWindow();
            chatDemoWindow.Show();
        }
    }
}
