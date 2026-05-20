using AIScribe_WPF.Helpers;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;

namespace AIScribe_WPF.Views
{
    public partial class LoginWindow : Window
    {
        private readonly HttpClient _httpClient = new HttpClient();

        private const string BaseUrl = "http://10.0.0.232:5000";
        //private const string BaseUrl = "https://localhost:7299";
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
                MessageBox.Show("Please enter email and password.");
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
                    MessageBox.Show("Login failed.");
                    return;
                }

                var result = await response.Content.ReadFromJsonAsync<LoginResponse>();

                if (result == null || string.IsNullOrWhiteSpace(result.Token))
                {
                    MessageBox.Show("Login succeeded, but no token was returned.");
                    return;
                }

                AppSession.JwtToken = result.Token;

                var scribeWindow = new ScribeWindow();
                scribeWindow.Show();

                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error calling API:\n{ex.Message}");
            }
        }
    }

    public class LoginRequest
    {
        public string Email { get; set; } = "";
        public string Password { get; set; } = "";
    }

    public class LoginResponse
    {
        public string Token { get; set; } = "";
    }
}