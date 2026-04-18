using System;
using System.Windows;
using System.Collections.Generic;
using EmbeddedGPT.Core.Configuration;

namespace EmbeddedGPT.Windows.Common
{
    public partial class ModelProviderEditDialog : Window
    {
        public string ProviderName { get; private set; } = "";
        public bool IsCustom { get; private set; } = false;
        public string ApiKey { get; private set; } = "";
        private readonly ModelProvider? _existingProvider;

        public ModelProviderEditDialog()
        {
            InitializeComponent();
            InitializeProviderComboBox();
        }

        public ModelProviderEditDialog(ModelProvider existingProvider)
        {
            InitializeComponent();
            _existingProvider = existingProvider;
            InitializeProviderComboBox();
            LoadExistingProvider();
        }

        private void InitializeProviderComboBox()
        {
            ProviderComboBox.ItemsSource = PredefinedProviders.AllProviders;
            ProviderComboBox.SelectedIndex = 0;
        }

        private void LoadExistingProvider()
        {
            if (_existingProvider != null)
            {
                // 设置厂商名称
                if (_existingProvider.IsCustom)
                {
                    CustomProviderNameLabel.Visibility = Visibility.Visible;
                    CustomProviderNameTextBox.Visibility = Visibility.Visible;
                    CustomProviderNameTextBox.Text = _existingProvider.ProviderName;
                }
                else
                {
                    CustomProviderNameLabel.Visibility = Visibility.Collapsed;
                    CustomProviderNameTextBox.Visibility = Visibility.Collapsed;
                    // 选择对应的预置厂商
                    var index = Array.IndexOf(PredefinedProviders.AllProviders, _existingProvider.ProviderName);
                    if (index >= 0)
                    {
                        ProviderComboBox.SelectedIndex = index;
                    }
                }

                // 设置 API Key
                ApiKeyPasswordBox.Password = _existingProvider.ApiKey;
            }
        }

        private void ProviderComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            var selectedProvider = ProviderComboBox.SelectedItem?.ToString();
            IsCustom = selectedProvider == PredefinedProviders.CUSTOM;

            if (IsCustom)
            {
                CustomProviderNameLabel.Visibility = Visibility.Visible;
                CustomProviderNameTextBox.Visibility = Visibility.Visible;
            }
            else
            {
                CustomProviderNameLabel.Visibility = Visibility.Collapsed;
                CustomProviderNameTextBox.Visibility = Visibility.Collapsed;
            }
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            var selectedProvider = ProviderComboBox.SelectedItem?.ToString();

            if (IsCustom)
            {
                if (string.IsNullOrWhiteSpace(CustomProviderNameTextBox.Text))
                {
                    MessageBox.Show("请输入自定义厂商名称", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                ProviderName = CustomProviderNameTextBox.Text.Trim();
            }
            else
            {
                ProviderName = selectedProvider ?? "";
            }

            if (string.IsNullOrWhiteSpace(ProviderName))
            {
                MessageBox.Show("厂商名称不能为空", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            ApiKey = ApiKeyPasswordBox.Password;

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