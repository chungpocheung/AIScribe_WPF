using System.Windows;

namespace AIScribe_WPF.Views
{
    public partial class EditRelatedScribeWindow : Window
    {
        public string?  RelationshipType { get; private set; }
        public double?  RelevanceScore   { get; private set; }

        public EditRelatedScribeWindow(
            string? patientName,
            string? currentRelationship,
            double? currentScore)
        {
            InitializeComponent();

            PatientLabel.Text            = patientName ?? "Unknown";
            RelationshipComboBox.Text    = currentRelationship ?? "";
            ScoreTextBox.Text            = currentScore?.ToString("0.##") ?? "";
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var scoreText = ScoreTextBox.Text.Trim();

            if (!string.IsNullOrEmpty(scoreText))
            {
                if (!double.TryParse(scoreText, out var score) || score < 0 || score > 1)
                {
                    MessageBox.Show("Relevance Score must be a number between 0.0 and 1.0.",
                        "Invalid Score", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                RelevanceScore = score;
            }
            else
            {
                RelevanceScore = null;
            }

            RelationshipType = string.IsNullOrWhiteSpace(RelationshipComboBox.Text)
                ? null : RelationshipComboBox.Text.Trim();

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
