using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Tasks;
using System.Windows;
using AIScribe_WPF.DTOs;
using AIScribe_WPF.Helpers;

namespace AIScribe_WPF
{
    public partial class LinkRelatedScribeWindow : Window
    {
        private readonly Guid _currentScribeId;
        private readonly string _apiBaseUrl;
        private readonly HttpClient _httpClient;

        public LinkRelatedScribeWindow(Guid currentScribeId, string apiBaseUrl)
        {
            InitializeComponent();

            _currentScribeId = currentScribeId;
            _apiBaseUrl      = apiBaseUrl.TrimEnd('/');

            _httpClient = new HttpClient(new UnauthorizedRedirectHandler())
            {
                BaseAddress = new Uri(_apiBaseUrl + "/")
            };

            if (!string.IsNullOrWhiteSpace(AppSession.JwtToken))
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", AppSession.JwtToken);

            StartDatePicker.SelectedDate = DateTime.Today.AddMonths(-3);
            EndDatePicker.SelectedDate   = DateTime.Today;

            Loaded += async (_, __) => await LoadCandidatesAsync();
        }

        private async void SearchButton_Click(object sender, RoutedEventArgs e) =>
            await LoadCandidatesAsync();

        private async Task LoadCandidatesAsync()
        {
            var startDate   = StartDatePicker.SelectedDate?.ToString("yyyy-MM-dd");
            var endDate     = EndDatePicker.SelectedDate?.ToString("yyyy-MM-dd");
            var patientName = Uri.EscapeDataString(PatientNameTextBox.Text ?? "");
            var keyword     = Uri.EscapeDataString(KeywordTextBox.Text ?? "");

            var url = $"api/Scribes/RelatedScribe/candidates/{_currentScribeId}" +
                      $"?startDate={startDate}&endDate={endDate}" +
                      $"&patientName={patientName}&keyword={keyword}";

            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var results = await response.Content
                .ReadFromJsonAsync<List<RelatedScribeCandidateDto>>();

            var viewModels = results?
                .Select(r => new RelatedScribeCandidateViewModel
                {
                    ScribeId      = r.ScribeId,
                    PatientName   = r.PatientName,
                    recordingDate = r.recordingDate,
                    Status        = r.Status,
                    NotesPreview  = r.NotesPreview
                })
                .ToList() ?? new();

            CandidateScribesGrid.ItemsSource = viewModels;
        }

        private async void LinkSelectedButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = (CandidateScribesGrid.ItemsSource as List<RelatedScribeCandidateViewModel>)
                ?.Where(x => x.IsSelected)
                .ToList() ?? new();

            if (!selected.Any())
            {
                MessageBox.Show("Please check at least one scribe to link.");
                return;
            }

            bool anyFailed = false;

            foreach (var item in selected)
            {
                var dto = new CreateRelatedScribeDto
                {
                    ScribeId         = _currentScribeId,
                    LinkedScribeId   = item.ScribeId,
                    RelationshipType = "ManualLink",
                    RelevanceScore   = null,
                    CreatedBy        = "doctor"
                };

                var response = await _httpClient.PostAsJsonAsync(
                    "api/scribes/RelatedScribe/create", dto);

                if (!response.IsSuccessStatusCode)
                    anyFailed = true;
            }

            if (anyFailed)
                MessageBox.Show("One or more links could not be created.");

            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    // View model wrapping RelatedScribeCandidateDto with a bindable IsSelected flag.
    public class RelatedScribeCandidateViewModel : INotifyPropertyChanged
    {
        private bool _isSelected;

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }

        public Guid     ScribeId      { get; set; }
        public string?  PatientName   { get; set; }
        public DateOnly? recordingDate { get; set; }
        public string?  Status        { get; set; }
        public string?  NotesPreview  { get; set; }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
