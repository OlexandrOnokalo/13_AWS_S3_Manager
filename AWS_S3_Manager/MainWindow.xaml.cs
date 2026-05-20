using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.Runtime;
using Microsoft.Win32;
using System.IO;
using System.Windows;

namespace AWS_S3_Manager
{
    public partial class MainWindow : Window
    {
        private const string BucketName = "pd411testbucket";
        private static readonly RegionEndpoint BucketRegion = RegionEndpoint.EUNorth1;

        private const string AccessKeyId = "";
        private const string SecretAccessKey = "";

        private readonly IAmazonS3 _s3Client;

        public MainWindow()
        {
            InitializeComponent();

            var credentials = new BasicAWSCredentials(AccessKeyId, SecretAccessKey);
            _s3Client = new AmazonS3Client(credentials, BucketRegion);

            Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadFilesAsync();
        }

        private async Task LoadFilesAsync()
        {
            SetButtonsEnabled(false);

            try
            {
                FilesListBox.Items.Clear();

                var request = new ListObjectsV2Request
                {
                    BucketName = BucketName
                };

                var response = await _s3Client.ListObjectsV2Async(request);

                foreach (var s3Object in response.S3Objects)
                {
                    if (!string.IsNullOrWhiteSpace(s3Object.Key))
                    {
                        FilesListBox.Items.Add(s3Object.Key);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Помилка завантаження списку файлів: {ex.Message}", "S3", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetButtonsEnabled(true);
            }
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadFilesAsync();
        }

        private async void UploadButton_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog();
            if (openFileDialog.ShowDialog() != true)
            {
                return;
            }

            SetButtonsEnabled(false);

            try
            {
                var filePath = openFileDialog.FileName;
                var key = Path.GetFileName(filePath);

                await using var fileStream = File.OpenRead(filePath);

                var request = new PutObjectRequest
                {
                    BucketName = BucketName,
                    Key = key,
                    InputStream = fileStream
                };

                await _s3Client.PutObjectAsync(request);

                MessageBox.Show("Файл успішно завантажено.", "S3", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadFilesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Помилка завантаження файлу: {ex.Message}", "S3", MessageBoxButton.OK, MessageBoxImage.Error);
                SetButtonsEnabled(true);
            }
        }

        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            if (FilesListBox.SelectedItem is not string key || string.IsNullOrWhiteSpace(key))
            {
                MessageBox.Show("Оберіть файл зі списку.", "S3", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var saveDialog = new SaveFileDialog
            {
                FileName = Path.GetFileName(key)
            };

            if (saveDialog.ShowDialog() != true)
            {
                return;
            }

            SetButtonsEnabled(false);

            try
            {
                var request = new GetObjectRequest
                {
                    BucketName = BucketName,
                    Key = key
                };

                using var response = await _s3Client.GetObjectAsync(request);
                await response.WriteResponseStreamToFileAsync(saveDialog.FileName, false, CancellationToken.None);

                MessageBox.Show("Файл успішно завантажено на комп'ютер.", "S3", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Помилка скачування файлу: {ex.Message}", "S3", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetButtonsEnabled(true);
            }
        }

        private void SetButtonsEnabled(bool enabled)
        {
            RefreshButton.IsEnabled = enabled;
            UploadButton.IsEnabled = enabled;
            DownloadButton.IsEnabled = enabled;
        }
    }
}