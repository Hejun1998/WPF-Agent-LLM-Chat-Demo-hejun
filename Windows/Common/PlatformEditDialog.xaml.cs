using System.Windows;
using EmbeddedGPT.Core.Configuration;

namespace EmbeddedGPT.Windows
{
    public partial class PlatformEditDialog : Window
    {
        public string PlatformName => PlatformNameTextBox.Text.Trim();
        public string BaseEndpoint => BaseEndpointTextBox.Text.Trim();

        // API端点
        public string ChatEndpoint => ChatEndpointTextBox.Text.Trim();
        public string DocParseEndpoint => DocParseEndpointTextBox.Text.Trim();
        public string CosCredentialEndpoint => CosCredentialEndpointTextBox.Text.Trim();
        public string CosBucket => CosBucketTextBox.Text.Trim();
        public string Region => RegionTextBox.Text.Trim();

        // 用于编辑模式
        private AgentPlatform _existingPlatform;

        public PlatformEditDialog()
        {
            InitializeComponent();
            Title = "添加平台";
        }

        public PlatformEditDialog(AgentPlatform platform)
        {
            InitializeComponent();
            Title = "编辑平台";
            _existingPlatform = platform;

            // 填充现有数据
            PlatformNameTextBox.Text = platform.PlatformName;
            BaseEndpointTextBox.Text = platform.BaseEndpoint;

            if (platform.Endpoints != null)
            {
                ChatEndpointTextBox.Text = platform.Endpoints.ChatEndpoint;
                DocParseEndpointTextBox.Text = platform.Endpoints.DocParseEndpoint;
                CosCredentialEndpointTextBox.Text = platform.Endpoints.CosCredentialEndpoint;
                CosBucketTextBox.Text = platform.Endpoints.CosBucket;
                RegionTextBox.Text = platform.Endpoints.Region;
            }
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(PlatformName))
            {
                MessageBox.Show("请输入平台名称", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrEmpty(BaseEndpoint))
            {
                MessageBox.Show("请输入基础端点", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}