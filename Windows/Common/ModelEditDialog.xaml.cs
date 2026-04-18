using System;
using System.Windows;
using EmbeddedGPT.Core.Configuration;

namespace EmbeddedGPT.Windows.Common
{
    public partial class ModelEditDialog : Window
    {
        public string ModelName { get; private set; } = "";
        public string Description { get; private set; } = "";
        public string Url { get; private set; } = "";

        private readonly ModelProvider _provider;
        private readonly ModelConfig? _existingModel;

        public ModelEditDialog(ModelProvider provider)
        {
            InitializeComponent();
            _provider = provider;
            InitializeDialog();
        }

        public ModelEditDialog(ModelProvider provider, ModelConfig existingModel)
        {
            InitializeComponent();
            _provider = provider;
            _existingModel = existingModel;
            InitializeDialog();
            LoadExistingModel();
        }

        private void InitializeDialog()
        {
            // 所有厂商的模型都需要填写 URL、名称和描述
        }

        private void LoadExistingModel()
        {
            if (_existingModel != null)
            {
                ModelNameTextBox.Text = _existingModel.ModelName;
                DescriptionTextBox.Text = _existingModel.Description;
                UrlTextBox.Text = _existingModel.Url;
            }
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(ModelNameTextBox.Text))
            {
                MessageBox.Show("模型名称不能为空", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(UrlTextBox.Text))
            {
                MessageBox.Show("模型 URL 不能为空", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            ModelName = ModelNameTextBox.Text.Trim();
            Description = DescriptionTextBox.Text.Trim();
            Url = UrlTextBox.Text.Trim();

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