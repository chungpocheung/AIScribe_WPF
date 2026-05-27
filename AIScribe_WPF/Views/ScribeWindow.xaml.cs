using AIScribe_WPF.DTO;
using AIScribe_WPF.DTOs;
using AIScribe_WPF.Helpers;
using System.Linq;
using Microsoft.Win32;
using NAudio.Wave;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Net.Http.Json;

namespace AIScribe_WPF.Views
{
    public partial class ScribeWindow : Window
    {
        private readonly HttpClient _httpClient;
        private const string BaseUrl = "http://10.0.0.232:5000/";
        //private const string BaseUrl = "https://localhost:7299";
        // local copy of the scribe list (so we can update rows in-place)
        private List<ScribeListItemDto> _scribes = new();

        // currently selected scribe in the list
        private Guid? _selectedScribeId;

        // scribe created for the active recording session
        private Guid? _activeRecordingScribeId;

        // default promptId returned by CreateScribe (used when no combobox selection overrides it)
        private int? _activeRecordingPromptId;

        // NAudio recording state
        private WaveInEvent? _waveIn;
        private WaveFileWriter? _waveWriter;
        private string? _tempWavPath;
        private TaskCompletionSource<bool>? _recordingStoppedTcs;

        private readonly DispatcherTimer _recordingTimer = new() { Interval = TimeSpan.FromSeconds(1) };
        private int _recordingSeconds;

        // ── Waveform visualizer ──────────────────────────────────────────
        private const int BarCount = 32;
        private readonly System.Windows.Shapes.Rectangle[] _bars = new System.Windows.Shapes.Rectangle[BarCount];
        private readonly double[]    _barLevels  = new double[BarCount];
        private DispatcherTimer?     _animTimer;
        private double               _animPhase;

        // Colour palette
        private static readonly SolidColorBrush _brushIdle       = new(Color.FromRgb(0xCC, 0xCC, 0xCC));
        private static readonly SolidColorBrush _brushRecording  = new(Color.FromRgb(0x4C, 0xAF, 0x50));
        private static readonly SolidColorBrush _brushProcessing = new(Color.FromRgb(0x21, 0x96, 0xF3));
        private static readonly SolidColorBrush _brushDone       = new(Color.FromRgb(0x43, 0xA0, 0x47));
        private static readonly SolidColorBrush _brushError      = new(Color.FromRgb(0xF4, 0x43, 0x36));

        private static readonly JsonSerializerOptions _jsonOptions =
            new() { PropertyNameCaseInsensitive = true };

        private ScribeListItemDto? _selectedScribe;

        public ScribeWindow()
        {
            InitializeComponent();

            _httpClient = new HttpClient(new UnauthorizedRedirectHandler())
            {
                BaseAddress = new Uri(BaseUrl)
            };

            if (!string.IsNullOrWhiteSpace(AppSession.JwtToken))
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", AppSession.JwtToken);

            _recordingTimer.Tick += RecordingTimer_Tick;
        }

        // ─────────────────────────────────────────────────────────────────
        // Window Loaded
        // ─────────────────────────────────────────────────────────────────

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            LoadMicDevices();
            DateRangeComboBox.SelectedIndex = 0;
            await LoadScribesAsync();
        }

        // ─────────────────────────────────────────────────────────────────
        // Part 4 helpers: Mic devices
        // ─────────────────────────────────────────────────────────────────

        private void LoadMicDevices()
        {
            MicComboBox.Items.Clear();
            for (int i = 0; i < WaveIn.DeviceCount; i++)
            {
                var caps = WaveIn.GetCapabilities(i);
                MicComboBox.Items.Add(caps.ProductName);
            }
            if (MicComboBox.Items.Count > 0)
                MicComboBox.SelectedIndex = 0;
        }

        // ─────────────────────────────────────────────────────────────────
        // Part 1: Search
        // ─────────────────────────────────────────────────────────────────

        private void DateRangeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DateRangeComboBox.SelectedItem is not ComboBoxItem item)
                return;
            ApplyDateRange(item.Content?.ToString() ?? "Last 7 days");
        }

        private void ApplyDateRange(string range)
        {
            var today = DateTime.Today;
            switch (range)
            {
                case "Last 7 days":
                    StartDatePicker.SelectedDate = today.AddDays(-7);
                    EndDatePicker.SelectedDate = today;
                    break;
                case "Last 14 days":
                    StartDatePicker.SelectedDate = today.AddDays(-14);
                    EndDatePicker.SelectedDate = today;
                    break;
                case "Last 30 days":
                    StartDatePicker.SelectedDate = today.AddDays(-30);
                    EndDatePicker.SelectedDate = today;
                    break;
                case "Last 60 days":
                    StartDatePicker.SelectedDate = today.AddDays(-60);
                    EndDatePicker.SelectedDate = today;
                    break;
            }
        }

        private async void SearchButton_Click(object sender, RoutedEventArgs e) =>
            await LoadScribesAsync();

        private async void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            PatientNameTextBox.Text = "";
            DateRangeComboBox.SelectedIndex = 0;
            await LoadScribesAsync();
        }

        private async Task LoadScribesAsync(Guid? selectScribeId = null)
        {
            if (StartDatePicker.SelectedDate == null || EndDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Please select start date and end date.");
                return;
            }

            var startDate = StartDatePicker.SelectedDate.Value.ToString("yyyy-MM-dd");
            var endDate   = EndDatePicker.SelectedDate.Value.ToString("yyyy-MM-dd");
            var patient   = Uri.EscapeDataString(PatientNameTextBox.Text.Trim());

            var url = $"api/scribes?startDate={startDate}&endDate={endDate}";
            if (!string.IsNullOrWhiteSpace(patient))
                url += $"&patientName={patient}";

            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to load scribes: {response.StatusCode}");
                return;
            }

            var json = await response.Content.ReadAsStringAsync();
            _scribes = JsonSerializer.Deserialize<List<ScribeListItemDto>>(json, _jsonOptions) ?? new();
            ScribesDataGrid.ItemsSource = null;
            ScribesDataGrid.ItemsSource = _scribes;

            // Select specific scribe if requested, otherwise default to first row
            if (selectScribeId.HasValue)
            {
                var target = _scribes.FirstOrDefault(s => s.ScribeId == selectScribeId.Value);
                if (target != null)
                {
                    ScribesDataGrid.SelectedItem = target;
                    ScribesDataGrid.ScrollIntoView(target);
                    return;
                }
            }

            if (_scribes.Count > 0)
                ScribesDataGrid.SelectedIndex = 0;
        }

        // ─────────────────────────────────────────────────────────────────
        // Part 2: List row actions
        // ─────────────────────────────────────────────────────────────────

        private async void ScribesDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ScribesDataGrid.SelectedItem is not ScribeListItemDto scribe)
                return;

            _selectedScribeId = scribe.ScribeId;
            RefineStatusLabel.Text = "";

            await Task.WhenAll(
                LoadScribeDetailsAsync(scribe.ScribeId),
                LoadUploadsAsync(scribe.ScribeId),
                LoadPromptsAsync(scribe.ScribeId),
                LoadRelatedScribesAsync());
        }

        private void PatientLink_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Hyperlink)?.DataContext is not ScribeListItemDto scribe)
                return;
            // Setting SelectedItem triggers ScribesDataGrid_SelectionChanged
            ScribesDataGrid.SelectedItem = scribe;
        }

        private async void RenameButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is not ScribeListItemDto scribe)
                return;

            var newName = Microsoft.VisualBasic.Interaction.InputBox(
                "Enter new patient name:", "Rename Patient", scribe.PatientName ?? "");

            if (string.IsNullOrWhiteSpace(newName))
                return;

            var body    = JsonSerializer.Serialize(new { patientName = newName });
            var content = new StringContent(body, Encoding.UTF8, "application/json");
            var response = await _httpClient.PutAsync(
                $"api/scribes/{scribe.ScribeId}/patient-name", content);

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to rename patient: {response.StatusCode}");
                return;
            }

            await LoadScribesAsync();
        }

        private async void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is not ScribeListItemDto scribe)
                return;

            var confirm = MessageBox.Show(
                $"Delete scribe for {scribe.PatientName}?",
                "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes)
                return;

            var response = await _httpClient.DeleteAsync($"api/scribes/{scribe.ScribeId}");
            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to delete scribe: {response.StatusCode}");
                return;
            }

            await LoadScribesAsync();
        }

        // ─────────────────────────────────────────────────────────────────
        // Part 3: Scribe details
        // ─────────────────────────────────────────────────────────────────

        private async Task LoadScribeDetailsAsync(Guid scribeId)
        {
            NotesTextBox.Text      = "Loading...";
            TranscriptTextBox.Text = "Loading...";

            var notesTask      = _httpClient.GetAsync($"api/scribes/{scribeId}/notes");
            var transcriptTask = _httpClient.GetAsync($"api/scribes/{scribeId}/transcript");

            await Task.WhenAll(notesTask, transcriptTask);

            var notesResponse = await notesTask;
            if (notesResponse.IsSuccessStatusCode)
            {
                var json = await notesResponse.Content.ReadAsStringAsync();
                var obj  = JsonSerializer.Deserialize<ScribeNotesResponse>(json);
                NotesTextBox.Text = NormalizeNewLines(obj?.Notes);
            }
            else
                NotesTextBox.Text = $"Failed: {notesResponse.StatusCode}";

            var transcriptResponse = await transcriptTask;
            if (transcriptResponse.IsSuccessStatusCode)
            {
                var json = await transcriptResponse.Content.ReadAsStringAsync();
                var obj  = JsonSerializer.Deserialize<ScribeTranscriptResponse>(json);
                TranscriptTextBox.Text = NormalizeNewLines(obj?.Transcript);
            }
            else
                TranscriptTextBox.Text = $"Failed: {transcriptResponse.StatusCode}";
        }

        private async Task LoadUploadsAsync(Guid scribeId)
        {
            var response = await _httpClient.GetAsync($"api/scribes/{scribeId}/additions");
            if (!response.IsSuccessStatusCode)
                return;
            var json    = await response.Content.ReadAsStringAsync();
            var uploads = JsonSerializer.Deserialize<List<ScribeAdditionInfoDto>>(json, _jsonOptions);
            UploadsDataGrid.ItemsSource = uploads;
        }

        private async void UploadFileButton_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureScribeSelected()) return;

            var dialog = new OpenFileDialog
            {
                Filter = "Documents|*.pdf;*.docx;*.doc;*.txt;*.xlsx;*.xls;*.csv" +
                         "|Images|*.jpg;*.jpeg;*.png|All files|*.*",
                Multiselect = true
            };
            if (dialog.ShowDialog() != true) return;

            foreach (var path in dialog.FileNames)
                await UploadFileAsync(path);

            await LoadUploadsAsync(_selectedScribeId!.Value);
        }

        // Shared upload logic used by button, drop zone, and drag-and-drop.
        private async Task UploadFileAsync(string filePath)
        {
            using var form       = new MultipartFormDataContent();
            using var fileStream = File.OpenRead(filePath);
            var fileContent      = new StreamContent(fileStream);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(fileContent, "file", Path.GetFileName(filePath));

            var response = await _httpClient.PostAsync(
                $"api/scribes/{_selectedScribeId}/upload-file", form);

            if (!response.IsSuccessStatusCode)
                MessageBox.Show($"Upload failed for '{Path.GetFileName(filePath)}': {response.StatusCode}");
        }

        // ─────────────────────────────────────────────────────────────────
        // Drag-and-drop zone
        // ─────────────────────────────────────────────────────────────────

        private void DropZone_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                SetDropZoneHighlight(true);
                e.Effects = DragDropEffects.Copy;
            }
            else
                e.Effects = DragDropEffects.None;
            e.Handled = true;
        }

        private void DropZone_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
                ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void DropZone_DragLeave(object sender, DragEventArgs e)
        {
            // Only un-highlight when the cursor actually leaves the zone boundary.
            var pos    = e.GetPosition(DropZone);
            var bounds = new Rect(0, 0, DropZone.ActualWidth, DropZone.ActualHeight);
            if (!bounds.Contains(pos))
                SetDropZoneHighlight(false);
        }

        private async void DropZone_Drop(object sender, DragEventArgs e)
        {
            SetDropZoneHighlight(false);

            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            if (!EnsureScribeSelected()) return;

            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files == null || files.Length == 0) return;

            DropZoneLabel.Text = "Uploading...";

            foreach (var path in files)
                await UploadFileAsync(path);

            DropZoneLabel.Text = "Drop files here or click to browse";
            await LoadUploadsAsync(_selectedScribeId!.Value);
        }

        private async void DropZone_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!EnsureScribeSelected()) return;

            var dialog = new OpenFileDialog
            {
                Filter = "Documents|*.pdf;*.docx;*.doc;*.txt;*.xlsx;*.xls;*.csv" +
                         "|Images|*.jpg;*.jpeg;*.png|All files|*.*",
                Multiselect = true
            };
            if (dialog.ShowDialog() != true) return;

            DropZoneLabel.Text = "Uploading...";

            foreach (var path in dialog.FileNames)
                await UploadFileAsync(path);

            DropZoneLabel.Text = "Drop files here or click to browse";
            await LoadUploadsAsync(_selectedScribeId!.Value);
        }

        private void SetDropZoneHighlight(bool active)
        {
            DropZoneRect.Stroke = new SolidColorBrush(active
                ? Color.FromRgb(0x21, 0x96, 0xF3)
                : Color.FromRgb(0xBB, 0xBB, 0xBB));
            DropZoneRect.Fill = new SolidColorBrush(active
                ? Color.FromArgb(30, 0x21, 0x96, 0xF3)
                : Color.FromRgb(0xFA, 0xFA, 0xFA));
        }

        private bool EnsureScribeSelected()
        {
            if (_selectedScribeId != null) return true;
            MessageBox.Show("Please select a scribe first.");
            return false;
        }

        private async void AddTextNoteButton_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureScribeSelected()) return;

            var text = Microsoft.VisualBasic.Interaction.InputBox(
                "Enter text note:", "Add Text Note", "");

            if (string.IsNullOrWhiteSpace(text))
                return;

            var body    = JsonSerializer.Serialize(new { inputText = text });
            var content = new StringContent(body, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(
                $"api/scribes/{_selectedScribeId}/upload-text", content);

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to add text note: {response.StatusCode}");
                return;
            }

            await LoadUploadsAsync(_selectedScribeId.Value);
        }

        private async void PreviewUploadButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is not ScribeAdditionInfoDto upload) return;
            if (_selectedScribeId == null) return;

            var win = new PreviewWindow { Owner = this };

            if (upload.InfoType == "Input text")
            {
                // Fetch the full text record from the API
                var resp = await _httpClient.GetAsync(
                    $"api/scribes/{_selectedScribeId}/texts/{upload.Id}");

                if (!resp.IsSuccessStatusCode)
                {
                    MessageBox.Show($"Failed to load note: {resp.StatusCode}");
                    return;
                }

                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var inputText = doc.RootElement.GetProperty("inputText").GetString() ?? "";
                var title     = upload.FileName ?? "Note";

                win.ShowText(title, inputText);
            }
            else
            {
                // Download the file bytes via the preview endpoint
                var resp = await _httpClient.GetAsync(
                    $"api/scribes/{_selectedScribeId}/files/{upload.Id}/preview");

                if (!resp.IsSuccessStatusCode)
                {
                    MessageBox.Show($"Failed to load file: {resp.StatusCode}");
                    return;
                }

                var bytes    = await resp.Content.ReadAsByteArrayAsync();
                var fileName = upload.FileName ?? "file";
                var ext      = Path.GetExtension(fileName).ToLowerInvariant();

                switch (ext)
                {
                    case ".jpg":
                    case ".jpeg":
                    case ".png":
                        win.ShowImage(fileName, bytes);
                        break;

                    case ".pdf":
                        win.ShowPdf(fileName, bytes);
                        break;

                    case ".txt":
                    case ".csv":
                        win.ShowText(fileName, Encoding.UTF8.GetString(bytes));
                        break;

                    default:
                        // Word, Excel, and anything else — save to temp and open externally
                        var tempPath = Path.Combine(Path.GetTempPath(),
                            $"aiscribe_preview_{Guid.NewGuid()}{ext}");
                        await File.WriteAllBytesAsync(tempPath, bytes);
                        win.ShowSystemMessage(fileName, tempPath);
                        break;
                }
            }

            win.ShowDialog();
        }

        private async void DeleteUploadButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is not ScribeAdditionInfoDto upload)
                return;
            if (_selectedScribeId == null)
                return;

            var confirm = MessageBox.Show(
                $"Delete '{upload.FileName}'?",
                "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes)
                return;

            var response = await _httpClient.DeleteAsync(
                $"api/scribes/{_selectedScribeId}/additions/{upload.Id}");

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to delete: {response.StatusCode}");
                return;
            }

            await LoadUploadsAsync(_selectedScribeId.Value);
        }

        // ─────────────────────────────────────────────────────────────────
        // Waveform visualizer
        // ─────────────────────────────────────────────────────────────────

        private void WaveformCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => InitBars();

        private void InitBars()
        {
            WaveformCanvas.Children.Clear();
            double w = WaveformCanvas.ActualWidth;
            double h = WaveformCanvas.ActualHeight;
            if (w <= 0 || h <= 0) return;

            double gap  = 2;
            double barW = Math.Max(1, (w - gap * (BarCount - 1)) / BarCount);

            for (int i = 0; i < BarCount; i++)
            {
                double barH = Math.Max(2, _barLevels[i] * h);
                var rect = new System.Windows.Shapes.Rectangle
                {
                    Width   = barW,
                    Height  = barH,
                    Fill    = _brushIdle,
                    RadiusX = 1,
                    RadiusY = 1
                };
                Canvas.SetLeft(rect, i * (barW + gap));
                Canvas.SetTop(rect, (h - barH) / 2);
                WaveformCanvas.Children.Add(rect);
                _bars[i] = rect;
            }
        }

        private void RedrawBars(SolidColorBrush fill)
        {
            double h = WaveformCanvas.ActualHeight;
            if (h <= 0) return;
            for (int i = 0; i < BarCount; i++)
            {
                if (_bars[i] == null) continue;
                double barH = Math.Max(2, _barLevels[i] * h);
                _bars[i].Height = barH;
                _bars[i].Fill   = fill;
                Canvas.SetTop(_bars[i], (h - barH) / 2);
            }
        }

        // Called from the NAudio thread — pushes one RMS sample into the scrolling buffer.
        private void PushAudioLevel(float rms)
        {
            // Amplify and clamp so quiet speech is still visible
            double level = Math.Min(1.0, rms * 6.0);

            // Scroll left, append new sample at the right
            for (int i = 0; i < BarCount - 1; i++)
                _barLevels[i] = _barLevels[i + 1];
            _barLevels[BarCount - 1] = level;

            Dispatcher.InvokeAsync(() => RedrawBars(_brushRecording));
        }

        // Sine-wave animation used for upload / transcription / note generation states.
        private void StartProcessingAnim(SolidColorBrush brush)
        {
            _animTimer?.Stop();
            _animPhase = 0;
            _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            _animTimer.Tick += (_, __) =>
            {
                _animPhase += 0.22;
                for (int i = 0; i < BarCount; i++)
                    _barLevels[i] = 0.15 + 0.40 * (Math.Sin(_animPhase + i * 0.38) * 0.5 + 0.5);
                RedrawBars(brush);
            };
            _animTimer.Start();
        }

        private void StopAnim()
        {
            _animTimer?.Stop();
            _animTimer = null;
        }

        private void ResetWaveform()
        {
            StopAnim();
            Array.Clear(_barLevels, 0, BarCount);
            RedrawBars(_brushIdle);
        }

        private void SetStatus(string message, SolidColorBrush brush)
        {
            ScribeStatusLabel.Text       = message;
            ScribeStatusLabel.Foreground = brush;
        }

        // ─────────────────────────────────────────────────────────────────
        // Updates a row in the local list and rebinds the DataGrid without losing selection.
        private void UpdateScribeInList(Guid scribeId, string? status = null, string? patientName = null)
        {
            var item = _scribes.FirstOrDefault(s => s.ScribeId == scribeId);
            if (item == null) return;

            if (status != null)      item.Status      = status;
            if (patientName != null) item.PatientName = patientName;

            var selected = ScribesDataGrid.SelectedItem;
            ScribesDataGrid.ItemsSource = null;
            ScribesDataGrid.ItemsSource = _scribes;
            ScribesDataGrid.SelectedItem = selected;
        }

        // ─────────────────────────────────────────────────────────────────
        // Part 4: Create Scribe — recording
        // ─────────────────────────────────────────────────────────────────

        private async void StartRecordingButton_Click(object sender, RoutedEventArgs e)
        {
            // 1. Create new scribe on the server
            var createResponse = await _httpClient.PostAsync("api/scribes", null);
            if (!createResponse.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to create scribe: {createResponse.StatusCode}");
                return;
            }

            var json = await createResponse.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            _activeRecordingScribeId = doc.RootElement.GetProperty("scribeId").GetGuid();
            _selectedScribeId        = _activeRecordingScribeId;

            // Extract the default promptId the API assigned to this new scribe
            _activeRecordingPromptId = null;
            if (doc.RootElement.TryGetProperty("promptText", out var promptTextEl)
                && int.TryParse(promptTextEl.GetString(), out var defaultPid))
            {
                _activeRecordingPromptId = defaultPid;
            }

            // 2. Insert temp entry at the top of the list immediately
            var tempScribe = new ScribeListItemDto
            {
                ScribeId      = _activeRecordingScribeId.Value,
                PatientName   = "Unknown",
                RecordingDate = DateTime.Today.ToString("yyyy-MM-dd"),
                RecordingTime = DateTime.Now.ToString("HH:mm:ss"),
                Status        = "Recording..."
            };
            _scribes.Insert(0, tempScribe);

            // Rebind and select row 0 without firing SelectionChanged
            // (we prime the detail panels manually below)
            ScribesDataGrid.SelectionChanged -= ScribesDataGrid_SelectionChanged;
            ScribesDataGrid.ItemsSource = null;
            ScribesDataGrid.ItemsSource = _scribes;
            ScribesDataGrid.SelectedIndex = 0;
            ScribesDataGrid.SelectionChanged += ScribesDataGrid_SelectionChanged;

            // 3. Prime detail panels for recording state
            NotesTextBox.Text      = "Recording in progress...";
            TranscriptTextBox.Text = "Recording in progress...";
            UploadsDataGrid.ItemsSource = null;
            RefineStatusLabel.Text = "";

            // 4. Reset waveform for fresh recording session
            ResetWaveform();

            // 5. Load prompts so doctor can pick one before stopping
            await LoadPromptsAsync(_activeRecordingScribeId.Value);

            // 6. Start NAudio capture
            _tempWavPath = Path.ChangeExtension(Path.GetTempFileName(), ".wav");
            _recordingStoppedTcs = new TaskCompletionSource<bool>();

            _waveIn = new WaveInEvent
            {
                DeviceNumber = MicComboBox.SelectedIndex >= 0 ? MicComboBox.SelectedIndex : 0,
                WaveFormat   = new WaveFormat(16000, 1)
            };
            _waveWriter = new WaveFileWriter(_tempWavPath, _waveIn.WaveFormat);
            _waveIn.DataAvailable += (s, a) =>
            {
                _waveWriter?.Write(a.Buffer, 0, a.BytesRecorded);

                // Compute RMS from 16-bit PCM samples and push to visualizer
                float sum = 0;
                int samples = a.BytesRecorded / 2;
                for (int i = 0; i < a.BytesRecorded - 1; i += 2)
                {
                    float norm = BitConverter.ToInt16(a.Buffer, i) / 32768f;
                    sum += norm * norm;
                }
                PushAudioLevel(samples > 0 ? (float)Math.Sqrt(sum / samples) : 0f);
            };

            _waveIn.RecordingStopped += (s, a) =>
            {
                _waveWriter?.Dispose();
                _waveWriter = null;
                _recordingStoppedTcs?.TrySetResult(true);
            };
            _waveIn.StartRecording();

            // 6. Start on-screen timer + status
            _recordingSeconds = 0;
            _recordingTimer.Start();

            StartRecordingButton.IsEnabled = false;
            StopUploadButton.IsEnabled     = true;
            SetStatus("● Recording...", _brushRecording);
        }

        private async void StopUploadButton_Click(object sender, RoutedEventArgs e)
        {
            if (_activeRecordingScribeId == null || _tempWavPath == null || _waveIn == null)
                return;

            var recordingId = _activeRecordingScribeId.Value;

            // 1. Stop recording — waits for RecordingStopped to flush the writer
            _waveIn.StopRecording();
            if (_recordingStoppedTcs != null)
                await _recordingStoppedTcs.Task;
            _waveIn.Dispose();
            _waveIn = null;
            _recordingTimer.Stop();

            StopUploadButton.IsEnabled     = false;
            StartRecordingButton.IsEnabled = false;
            UpdateScribeInList(recordingId, status: "Uploading...");
            StartProcessingAnim(_brushProcessing);
            SetStatus("↑ Uploading audio...", _brushProcessing);

            try
            {
                // 2. Upload audio → transcribe
                using var form       = new MultipartFormDataContent();
                using var fileStream = File.OpenRead(_tempWavPath);
                var fileContent      = new StreamContent(fileStream);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
                form.Add(fileContent, "file", "recording.wav");

                var audioResponse = await _httpClient.PostAsync(
                    $"api/scribes/{recordingId}/audio/process", form);

                if (!audioResponse.IsSuccessStatusCode)
                {
                    var err = await audioResponse.Content.ReadAsStringAsync();
                    UpdateScribeInList(recordingId, status: "Failed");
                    StopAnim();
                    RedrawBars(_brushError);
                    SetStatus($"✗ Upload failed: {audioResponse.StatusCode}", _brushError);
                    MessageBox.Show($"Audio upload failed ({audioResponse.StatusCode}):\n{err}");
                    return;
                }

                var audioJson = await audioResponse.Content.ReadAsStringAsync();
                using var audioDoc = JsonDocument.Parse(audioJson);
                var transcript = audioDoc.RootElement.GetProperty("transcript").GetString();

                UpdateScribeInList(recordingId, status: "Transcribed");
                TranscriptTextBox.Text = NormalizeNewLines(transcript);
                SetStatus("↻ Transcribed — generating notes...", _brushProcessing);

                // 3. Auto-generate notes.
                //    Priority: doctor's combobox selection → default promptId from CreateScribe.
                int? resolvedPromptId = (PromptComboBox.SelectedItem as ScribePromptListItemDto)?.PromptId
                                        ?? _activeRecordingPromptId;

                if (resolvedPromptId.HasValue)
                {
                    UpdateScribeInList(recordingId, status: "Generating Notes...");
                    SetStatus("↻ Generating notes...", _brushProcessing);

                    var notesBody = JsonSerializer.Serialize(new
                    {
                        promptId        = resolvedPromptId.Value,
                        patientNameFlag = (PatientNameFlagComboBox.SelectedItem as ComboBoxItem)
                                              ?.Content?.ToString() ?? "Yes"
                    });
                    var notesContent = new StringContent(notesBody, Encoding.UTF8, "application/json");

                    var notesResponse = await _httpClient.PostAsync(
                        $"api/scribes/{recordingId}/generate-notes", notesContent);

                    if (notesResponse.IsSuccessStatusCode)
                    {
                        var notesJson = await notesResponse.Content.ReadAsStringAsync();
                        using var notesDoc = JsonDocument.Parse(notesJson);
                        var notes       = notesDoc.RootElement.GetProperty("notes").GetString();
                        var patientName = notesDoc.RootElement.GetProperty("patientName").GetString();

                        NotesTextBox.Text = NormalizeNewLines(notes);
                        UpdateScribeInList(recordingId, status: "Notes Generated", patientName: patientName);

                        var dateStr = DateTime.Today.ToString("yyyy-MM-dd");
                        StopAnim();
                        RedrawBars(_brushDone);
                        SetStatus($"✓ Notes generated for {patientName} recorded at {dateStr}", _brushDone);
                    }
                    else
                    {
                        StopAnim();
                        RedrawBars(_brushError);
                        SetStatus("✗ Note generation failed", _brushError);
                    }
                }
                else
                {
                    StopAnim();
                    RedrawBars(_brushDone);
                    SetStatus("✓ Transcribed — no prompt selected", _brushDone);
                }

                // 4. Reload list from server for final persisted state, keep scribe selected
                await LoadScribesAsync(selectScribeId: recordingId);
            }
            finally
            {
                if (_tempWavPath != null && File.Exists(_tempWavPath))
                    File.Delete(_tempWavPath);

                _tempWavPath              = null;
                _activeRecordingScribeId  = null;
                _activeRecordingPromptId  = null;
                _recordingStoppedTcs      = null;
                StartRecordingButton.IsEnabled = true;
                RecordingTimerLabel.Text = "00:00:00";
            }
        }

        private void RecordingTimer_Tick(object? sender, EventArgs e)
        {
            _recordingSeconds++;
            RecordingTimerLabel.Text =
                TimeSpan.FromSeconds(_recordingSeconds).ToString(@"hh\:mm\:ss");
        }

        // ─────────────────────────────────────────────────────────────────
        // Part 5: Doctor Refine
        // ─────────────────────────────────────────────────────────────────

        private async Task LoadPromptsAsync(Guid scribeId)
        {
            PromptComboBox.ItemsSource = null;

            var response = await _httpClient.GetAsync($"api/Prompt/{scribeId}/prompts");
            if (!response.IsSuccessStatusCode)
                return;

            var json    = await response.Content.ReadAsStringAsync();
            var prompts = JsonSerializer.Deserialize<List<ScribePromptListItemDto>>(json, _jsonOptions);

            PromptComboBox.ItemsSource = prompts;

            if (prompts == null || prompts.Count == 0)
                return;

            // Pre-select the prompt already linked to this scribe
            var current = prompts.Find(p => p.IsCurrentPrompt);
            PromptComboBox.SelectedItem = current ?? (object)prompts[0];
        }

        private async void RegenerateNotesButton_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedScribeId == null)
            {
                MessageBox.Show("Please select a scribe from the list first.");
                return;
            }

            if (PromptComboBox.SelectedItem is not ScribePromptListItemDto prompt)
            {
                MessageBox.Show("Please select a prompt template.");
                return;
            }

            var patientNameFlag =
                (PatientNameFlagComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "No";

            var body = JsonSerializer.Serialize(new
            {
                promptId        = prompt.PromptId,
                feedback        = FeedbackTextBox.Text.Trim(),
                patientNameFlag = patientNameFlag
            });

            var content = new StringContent(body, Encoding.UTF8, "application/json");

            // Show animation and status for regeneration
            var currentScribe = _scribes.FirstOrDefault(s => s.ScribeId == _selectedScribeId.Value);
            var patientName   = currentScribe?.PatientName ?? "patient";
            var recordedAt    = currentScribe?.RecordingDate ?? DateTime.Today.ToString("yyyy-MM-dd");

            StartProcessingAnim(_brushProcessing);
            SetStatus($"↻ Regenerating notes for {patientName} recorded at {recordedAt}...", _brushProcessing);
            RefineStatusLabel.Text       = "Regenerating...";
            RefineStatusLabel.Foreground = Brushes.Gray;

            var response = await _httpClient.PostAsync(
                $"api/scribes/{_selectedScribeId}/regenerate-notes", content);

            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync();
                StopAnim();
                RedrawBars(_brushError);
                SetStatus($"✗ Regeneration failed: {response.StatusCode}", _brushError);
                RefineStatusLabel.Text       = $"Failed: {response.StatusCode}";
                RefineStatusLabel.Foreground = Brushes.Red;
                MessageBox.Show($"Regenerate failed ({response.StatusCode}):\n{err}");
                return;
            }

            StopAnim();
            RedrawBars(_brushDone);
            SetStatus($"✓ Notes regenerated for {patientName} recorded at {recordedAt}", _brushDone);
            RefineStatusLabel.Text       = "Notes regenerated!";
            RefineStatusLabel.Foreground = Brushes.Green;

            await LoadScribeDetailsAsync(_selectedScribeId.Value);
            await LoadScribesAsync(selectScribeId: _selectedScribeId);
        }

        // ─────────────────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────────────────

        private string NormalizeNewLines(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return "";

            return text
                .Replace("\\n", "\n")
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Replace("\n", Environment.NewLine);
        }

        private async Task LoadRelatedScribesAsync()
        {
            if (_selectedScribeId == null) return;

            var response = await _httpClient.GetAsync(
                $"api/scribes/RelatedScribe/list/{_selectedScribeId.Value}");

            if (!response.IsSuccessStatusCode)
                return;

            var json    = await response.Content.ReadAsStringAsync();
            var related = JsonSerializer.Deserialize<List<RelatedScribeDto>>(json, _jsonOptions);
            RelatedScribesGrid.ItemsSource = related;
        }

        //private async void RecentScribesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        //{
        //    if (RecentScribesGrid.SelectedItem is ScribeDto selected)
        //    {
        //        _selectedScribe = selected;

        //        //await LoadSelectedScribeAsync(selected);
        //        await LoadUploadsAsync(selected.ScribeId);
        //        await LoadRelatedScribesAsync();
        //    }
        //}

        private async void LinkPreviousScribeButton_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedScribeId == null || _selectedScribeId == Guid.Empty)
            {
                MessageBox.Show("Please select a current scribe first.");
                return;
            }

            //var window = new LinkRelatedScribeWindow(_selectedScribeId.Value, BaseUrl);
            var window = new LinkRelatedScribeWindow(
                _selectedScribeId.Value,
                BaseUrl);
            window.Owner = this;

            var result = window.ShowDialog();

            if (result == true)
            {
                await LoadRelatedScribesAsync();
            }
        }

        private async void RelatedScribePatientLink_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Hyperlink)?.DataContext is not RelatedScribeDto related)
                return;

            var response = await _httpClient.GetAsync(
                $"api/scribes/{related.LinkedScribeId}/notes");

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to load notes: {response.StatusCode}");
                return;
            }

            var json = await response.Content.ReadAsStringAsync();
            var obj   = JsonSerializer.Deserialize<ScribeNotesResponse>(json);
            var notes = NormalizeNewLines(obj?.Notes);

            var dateStr = related.RecordedDate?.ToString("yyyy-MM-dd") ?? "";
            var title   = $"{related.PatientName}  —  {dateStr}";

            var win = new PreviewWindow { Owner = this };
            win.ShowText(title, string.IsNullOrWhiteSpace(notes) ? "(No notes generated yet)" : notes);
            win.ShowDialog();
        }

        private async void EditRelatedScribeButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is not RelatedScribeDto related)
                return;

            var dialog = new EditRelatedScribeWindow(
                related.PatientName,
                related.RelationshipType,
                related.RelevanceScore)
            { Owner = this };

            if (dialog.ShowDialog() != true)
                return;

            var body = JsonSerializer.Serialize(new
            {
                relationshipType = dialog.RelationshipType,
                relevanceScore   = dialog.RelevanceScore
            });
            var content = new StringContent(body, Encoding.UTF8, "application/json");

            var response = await _httpClient.PutAsync(
                $"api/scribes/RelatedScribe/{related.RelatedScribeId}", content);

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to update: {response.StatusCode}");
                return;
            }

            await LoadRelatedScribesAsync();
        }

        private void NavPrompts_Click(object sender, RoutedEventArgs e)
        {
            var promptWindow = new PromptWindow();
            WindowHelper.OpenOnSameMonitor(this, promptWindow);
            this.Close();
        }

        private async void RemoveRelatedScribeRowButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is not RelatedScribeDto selected)
                return;

            var confirm = MessageBox.Show(
                $"Remove link to '{selected.PatientName}'?",
                "Confirm Remove",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes)
                return;

            var response = await _httpClient.DeleteAsync(
                $"api/scribes/RelatedScribe/{selected.RelatedScribeId}");

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show($"Failed to remove link: {response.StatusCode}");
                return;
            }

            await LoadRelatedScribesAsync();
        }

    }
}
