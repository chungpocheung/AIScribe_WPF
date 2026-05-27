using AIScribe_WPF.Helpers;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace AIScribe_WPF.Views
{
    public partial class LoginWindow : Window
    {
        private readonly HttpClient _httpClient = new HttpClient();

        private const string BaseUrl = "http://10.0.0.232:5000";

        public LoginWindow()
        {
            InitializeComponent();
        }

        private async void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            var email = EmailTextBox.Text.Trim();
            var password = PasswordBox.Password;

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                System.Windows.MessageBox.Show("Please enter email and password.");
                return;
            }

            try
            {
                var request = new LoginRequest
                {
                    Email = email,
                    Password = password
                };

                var response = await _httpClient.PostAsJsonAsync($"{BaseUrl}/api/auth/login", request);

                if (!response.IsSuccessStatusCode)
                {
                    System.Windows.MessageBox.Show("Login failed.");
                    return;
                }

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                string? token = null;
                if (root.TryGetProperty("token", out var tokEl) ||
                    root.TryGetProperty("accessToken", out tokEl) ||
                    root.TryGetProperty("AccessToken", out tokEl))
                    token = tokEl.GetString()?.Trim();

                Guid doctorId = Guid.Empty;
                if (root.TryGetProperty("doctorId", out var idEl) ||
                    root.TryGetProperty("DoctorId", out idEl))
                    Guid.TryParse(idEl.GetString(), out doctorId);

                if (string.IsNullOrWhiteSpace(token))
                {
                    System.Windows.MessageBox.Show("Login succeeded, but no token was returned.");
                    return;
                }

                // If doctorId was not in the response body, extract it from the JWT payload
                if (doctorId == Guid.Empty)
                    doctorId = ExtractDoctorIdFromJwt(token);

                AppSession.JwtToken = token;
                AppSession.DoctorId = doctorId;

                var scribeWindow = new ScribeWindow();
                WindowHelper.OpenOnSameMonitor(this, scribeWindow);
                this.Close();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error calling API:\n{ex.Message}");
            }
        }

        private static Guid ExtractDoctorIdFromJwt(string token)
        {
            var parts = token.Split('.');
            if (parts.Length < 2) return Guid.Empty;

            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');

            try
            {
                var json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("DoctorId", out var el) && Guid.TryParse(el.GetString(), out var id))
                    return id;
            }
            catch { }

            return Guid.Empty;
        }
    }

    public class LoginRequest
    {
        public string Email { get; set; } = "";
        public string Password { get; set; } = "";
    }
}
