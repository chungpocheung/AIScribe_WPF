using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using System.Windows;
using AIScribe_WPF.DTOs;
using System.Net.Http.Headers;
using AIScribe_WPF.Helpers;

namespace AIScribe_WPF
{
    public partial class LinkRelatedScribeWindow : Window
    {
        private readonly Guid _currentScribeId;
        private readonly string _apiBaseUrl;
        private readonly HttpClient _httpClient = new HttpClient();


        public LinkRelatedScribeWindow(Guid currentScribeId, string apiBaseUrl)
        {
            InitializeComponent();

            _currentScribeId = currentScribeId;
            _apiBaseUrl = apiBaseUrl.TrimEnd('/');

            _httpClient = new HttpClient(new UnauthorizedRedirectHandler())
            {
                BaseAddress = new Uri(_apiBaseUrl)
            };

            if (!string.IsNullOrWhiteSpace(AppSession.JwtToken))
            {
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", AppSession.JwtToken);
            }

            StartDatePicker.SelectedDate = DateTime.Today.AddMonths(-3);
            EndDatePicker.SelectedDate = DateTime.Today;

            Loaded += async (_, __) => await LoadCandidatesAsync();
        }
        private async void SearchButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadCandidatesAsync();
        }

        private async Task LoadCandidatesAsync()
        {
            var startDate = StartDatePicker.SelectedDate?.ToString("yyyy-MM-dd");
            var endDate = EndDatePicker.SelectedDate?.ToString("yyyy-MM-dd");
            var patientName = Uri.EscapeDataString(PatientNameTextBox.Text ?? "");
            var keyword = Uri.EscapeDataString(KeywordTextBox.Text ?? "");

            var url =
                $"{_apiBaseUrl}/api/Scribes/RelatedScribe/candidates/{_currentScribeId}" +
                $"?startDate={startDate}&endDate={endDate}&patientName={patientName}&keyword={keyword}";

            //var results = await _httpClient.GetFromJsonAsync<List<RelatedScribeCandidateDto>>(url);
            //MessageBox.Show(url);

            var response = await _httpClient.GetAsync(url);

            var responseText = await response.Content.ReadAsStringAsync();

            //MessageBox.Show(responseText);

            response.EnsureSuccessStatusCode();

            var results = await response.Content
                .ReadFromJsonAsync<List<RelatedScribeCandidateDto>>();
            CandidateScribesGrid.ItemsSource = results;
        }

        private async void LinkSelectedButton_Click(object sender, RoutedEventArgs e)
        {
            if (CandidateScribesGrid.SelectedItem is not RelatedScribeCandidateDto selected)
            {
                MessageBox.Show("Please select a previous scribe.");
                return;
            }

            var dto = new CreateRelatedScribeDto
            {
                ScribeId = _currentScribeId,
                LinkedScribeId = selected.ScribeId,
                RelationshipType = "ManualLink",
                RelevanceScore = null,
                CreatedBy = "doctor"
            };

            var response = await _httpClient.PostAsJsonAsync(
                $"{_apiBaseUrl}/RelatedScribe/create",
                dto);

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show("Failed to link related scribe.");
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
