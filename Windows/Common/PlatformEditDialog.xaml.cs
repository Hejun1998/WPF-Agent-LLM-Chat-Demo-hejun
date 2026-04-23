using System.Windows;
using System.Windows.Controls;
using EmbeddedGPT.Core.Configuration;

namespace EmbeddedGPT.Windows.Common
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

        // 认证配置
        public string AuthType => ((AuthTypeComboBox.SelectedItem as ComboBoxItem)?.Content.ToString()?.StartsWith("Token") == true) ? "Token" : "AppKey";
        public string AuthEndpoint => AuthEndpointTextBox.Text.Trim();
        public string Username => UsernameTextBox.Text.Trim();
        public string Password => PasswordBox.Password;
        public string Domain => DomainTextBox.Text.Trim();
        public string TenantId => TenantIdTextBox.Text.Trim();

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

            // 填充认证配置
            if (platform.AuthType == "Token")
            {
                AuthTypeComboBox.SelectedIndex = 1;
            }
            else
            {
                AuthTypeComboBox.SelectedIndex = 0;
            }

            AuthEndpointTextBox.Text = platform.AuthEndpoint ?? "";
            UsernameTextBox.Text = platform.Username ?? "";
            PasswordBox.Password = platform.Password ?? "";
            DomainTextBox.Text = platform.Domain ?? "LOCAL";
            TenantIdTextBox.Text = platform.TenantId ?? "bco-ai";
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

            // Token认证时验证必填字段
            if (AuthType == "Token")
            {
                if (string.IsNullOrEmpty(AuthEndpoint))
                {
                    MessageBox.Show("请选择Token认证方式，请输入认证端点", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (string.IsNullOrEmpty(Username))
                {
                    MessageBox.Show("请选择Token认证方式，请输入工号/用户名", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (string.IsNullOrEmpty(Password))
                {
                    MessageBox.Show("请选择Token认证方式，请输入密码", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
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
