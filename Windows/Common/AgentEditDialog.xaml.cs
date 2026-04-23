using System.Windows;
using EmbeddedGPT.Core.Configuration;

namespace EmbeddedGPT.Windows
{
    public partial class AgentEditDialog : Window
    {
        public string AgentName => AgentNameTextBox.Text.Trim();
        public string AppKey => AppKeyTextBox.Text.Trim();
        public string AgentId => AgentIdTextBox.Text.Trim();
        public string Description => DescriptionTextBox.Text.Trim();

        private AgentConfig _existingAgent;

        public AgentEditDialog()
        {
            InitializeComponent();
            Title = "添加智能体";
        }

        public AgentEditDialog(AgentConfig agent)
        {
            InitializeComponent();
            Title = "编辑智能体";
            _existingAgent = agent;

            // 填充现有数据
            AgentNameTextBox.Text = agent.AgentName;
            AppKeyTextBox.Text = agent.AppKey;
            AgentIdTextBox.Text = agent.AgentId ?? "";
            DescriptionTextBox.Text = agent.Description;
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(AgentName))
            {
                MessageBox.Show("请输入智能体名称", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrEmpty(AppKey))
            {
                MessageBox.Show("请输入AppKey", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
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