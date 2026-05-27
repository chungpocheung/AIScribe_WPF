using AIScribe_WPF.DTOs;
using AIScribe_WPF.Helpers;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AIScribe_WPF.Views
{
    public partial class PromptWindow : Window
    {
        private readonly HttpClient _httpClient;
        private const string BaseUrl = "http://10.0.0.232:5000/";

        private static readonly JsonSerializerOptions _jsonOptions =
            new() { PropertyNameCaseInsensitive = true };

        private List<PromptDto> _prompts = new();
        private int? _selectedPromptId;

        public PromptWindow()
        {
            InitializeComponent();

            _httpClient = new HttpClient(new UnauthorizedRedirectHandler())
            {
                BaseAddress = new Uri(BaseUrl)
            };

            if (!string.IsNullOrWhiteSpace(AppSession.JwtToken))
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", AppSession.JwtToken);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadPromptsAsync();
        }

        // ─────────────────────────────────────────────────────────────────
        // Navigation
        // ─────────────────────────────────────────────────────────────────

        private void NavScribe_Click(object sender, RoutedEventArgs e)
        {
            var scribeWindow = new ScribeWindow();
            WindowHelper.OpenOnSameMonitor(this, scribeWindow);
            this.Close();
        }

        // ─────────────────────────────────────────────────────────────────
        // Load
        // ─────────────────────────────────────────────────────────────────

        private async Task LoadPromptsAsync()
        {
            var response = await _httpClient.GetAsync("api/Prompt");
            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to load prompts: {response.StatusCode}");
                return;
            }

            var json = await response.Content.ReadAsStringAsync();
            _prompts = JsonSerializer.Deserialize<List<PromptDto>>(json, _jsonOptions) ?? new();

            var selectedId = _selectedPromptId;
            PromptListBox.ItemsSource = null;
            PromptListBox.ItemsSource = _prompts;

            if (selectedId.HasValue)
                PromptListBox.SelectedItem = _prompts.FirstOrDefault(p => p.PromptId == selectedId.Value);
            else
                PromptListBox.SelectedItem = _prompts.FirstOrDefault(p => p.DefaultPrompt) ?? _prompts.FirstOrDefault();
        }

        // ─────────────────────────────────────────────────────────────────
        // List selection
        // ─────────────────────────────────────────────────────────────────

        private void PromptNameLink_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as System.Windows.Documents.Hyperlink)?.DataContext is PromptDto prompt)
                PromptListBox.SelectedItem = prompt;
        }

        private void PromptListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (PromptListBox.SelectedItem is not PromptDto prompt)
                return;

            _selectedPromptId = prompt.PromptId;
            PromptNameTextBox.Text = prompt.PromptName ?? "";
            PromptHeadTextBox.Text = prompt.PromptHead ?? "";
            SaveStatusLabel.Text = "";
        }

        // ─────────────────────────────────────────────────────────────────
        // Set default (radio button)
        // ─────────────────────────────────────────────────────────────────

        private async void DefaultPromptRadio_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as RadioButton)?.DataContext is not PromptDto prompt)
                return;

            var payload = JsonSerializer.Serialize(new { promptId = prompt.PromptId });
            var content = new StringContent(payload, Encoding.UTF8, "application/json");

            var response = await _httpClient.PutAsync("api/Prompt/defaultPrompt", content);
            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to set default prompt: {response.StatusCode}");
                await LoadPromptsAsync();
                return;
            }

            foreach (var p in _prompts)
                p.DefaultPrompt = p.PromptId == prompt.PromptId;

            PromptListBox.ItemsSource = null;
            PromptListBox.ItemsSource = _prompts;
            PromptListBox.SelectedItem = _prompts.FirstOrDefault(p => p.PromptId == prompt.PromptId);
        }

        // ─────────────────────────────────────────────────────────────────
        // New / Save / Delete
        // ─────────────────────────────────────────────────────────────────

        private void NewPromptButton_Click(object sender, RoutedEventArgs e)
        {
            _selectedPromptId = null;
            PromptListBox.SelectedItem = null;
            PromptNameTextBox.Text = "";
            PromptHeadTextBox.Text = "";
            SaveStatusLabel.Text = "";
            PromptNameTextBox.Focus();
        }

        private async void SavePromptButton_Click(object sender, RoutedEventArgs e)
        {
            var name = PromptNameTextBox.Text.Trim();
            var head = PromptHeadTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Please enter a prompt name.");
                return;
            }

            var payload = JsonSerializer.Serialize(new
            {
                promptName = name,
                promptHead = head,
                promptRole = "system",
                doctorId   = AppSession.DoctorId
            });
            var content = new StringContent(payload, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("api/Prompt/SavePrompt", content);

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to save prompt: {response.StatusCode}");
                return;
            }

            SaveStatusLabel.Text = "Saved!";
            SaveStatusLabel.Foreground = Brushes.Green;
            await LoadPromptsAsync();
        }

        private async void DeletePromptButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_selectedPromptId.HasValue)
            {
                MessageBox.Show("Please select a prompt to delete.");
                return;
            }

            var confirm = MessageBox.Show(
                $"Delete '{PromptNameTextBox.Text}'?",
                "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes)
                return;

            var response = await _httpClient.DeleteAsync(
                $"api/Prompt/DeletePrompt/{_selectedPromptId.Value}");

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to delete prompt: {response.StatusCode}");
                return;
            }

            _selectedPromptId = null;
            PromptNameTextBox.Text = "";
            PromptHeadTextBox.Text = "";
            SaveStatusLabel.Text = "";
            await LoadPromptsAsync();
        }
    }
}
