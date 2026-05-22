using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace AIScribe_WPF.Views
{
    public partial class PreviewWindow : Window
    {
        private string? _tempFilePath;

        public PreviewWindow()
        {
            InitializeComponent();
        }

        // Plain text — input notes, TXT, CSV
        public void ShowText(string title, string content)
        {
            Title = title;
            TitleLabel.Text = title;
            TextPreview.Text = content;
            TextPreview.Visibility = Visibility.Visible;
        }

        // Image — JPG, PNG
        public void ShowImage(string title, byte[] bytes)
        {
            Title = title;
            TitleLabel.Text = title;

            using var ms = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = ms;
            bitmap.EndInit();
            bitmap.Freeze();

            ImagePreview.Source = bitmap;
            ImageScroller.Visibility = Visibility.Visible;
        }

        // PDF — rendered inside the window via WebBrowser
        public void ShowPdf(string title, byte[] bytes)
        {
            Title = title;
            TitleLabel.Text = title;

            // Save to a uniquely named temp file so WebBrowser can navigate to it
            _tempFilePath = Path.Combine(Path.GetTempPath(), $"aiscribe_preview_{Guid.NewGuid()}.pdf");
            File.WriteAllBytes(_tempFilePath, bytes);

            WebPreview.Navigate(new Uri(_tempFilePath));
            WebPreview.Visibility = Visibility.Visible;
        }

        // Word / Excel / other — opened in the system's default application
        public void ShowSystemMessage(string title, string filePath)
        {
            Title = title;
            TitleLabel.Text = title;
            _tempFilePath = filePath;

            MessageLabel.Text = $"'{title}' has been opened in your system viewer.";
            MessageBorder.Visibility = Visibility.Visible;

            System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(filePath) { UseShellExecute = true });
        }

        // Clean up any temp files written for this preview
        private void Window_Closed(object sender, EventArgs e)
        {
            if (_tempFilePath != null && File.Exists(_tempFilePath))
            {
                try { File.Delete(_tempFilePath); } catch { /* ignore if still locked */ }
            }
        }
    }
}
