using AIScribe_WPF.Views;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace AIScribe_WPF.Helpers
{
    /// <summary>
    /// Intercepts every HTTP response. On 401 (token expired / invalid),
    /// clears the session, opens LoginWindow, and closes all other windows.
    /// </summary>
    public class UnauthorizedRedirectHandler : DelegatingHandler
    {
        // Prevents multiple concurrent 401 responses from opening several LoginWindows.
        private static int _isRedirecting = 0;

        public UnauthorizedRedirectHandler()
            : base(new HttpClientHandler()) { }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                // Only one thread enters the redirect block.
                if (Interlocked.CompareExchange(ref _isRedirecting, 1, 0) == 0)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        AppSession.JwtToken = "";

                        var loginWindow = new LoginWindow();
                        loginWindow.Show();

                        // Close every other open window (ScribeWindow, etc.)
                        foreach (var window in Application.Current.Windows
                            .OfType<Window>()
                            .Where(w => w != loginWindow)
                            .ToList())
                        {
                            window.Close();
                        }
                    });

                    // Reset flag so future login sessions work normally.
                    Interlocked.Exchange(ref _isRedirecting, 0);
                }
            }

            return response;
        }
    }
}
