using Amazon;             // RegionEndpoint живе тут
using Amazon.S3;          // сам клієнт S3 і AmazonS3Exception
using Amazon.S3.Model;    // моделі запитів і відповідей — ListObjectsV2Request, PutObjectRequest тощо
using Amazon.Runtime;     // BasicAWSCredentials живе саме тут, не в Amazon.S3
using Microsoft.Win32;    // OpenFileDialog і SaveFileDialog — системні діалоги Windows
using System.IO;          // File.OpenRead і Path.GetFileName
using System.Windows;     // WPF: Window, MessageBox, RoutedEventArgs

namespace AWS_S3_Manager
{
    public partial class MainWindow : Window
    {
        private const string BucketName = "pd411testbucket";                            // ім'я мого тестового бакету в AWS
        private static readonly RegionEndpoint BucketRegion = RegionEndpoint.EUNorth1; // бакет живе в Стокгольмі (EU North 1)

        // ключі зараз порожні — для демо норм, але в реальному проєкті тягнув би з env або AWS credentials file
        private const string AccessKeyId = "";
        private const string SecretAccessKey = "";

        private readonly IAmazonS3 _s3Client; // зберігаю клієнт у полі, щоб усі методи мали до нього доступ

        public MainWindow()
        {
            InitializeComponent(); // запускаю XAML-розмітку, без цього вікно не побудується

            // один клієнт на весь час роботи вікна — він потокобезпечний, нема сенсу створювати новий для кожної операції
            var credentials = new BasicAWSCredentials(AccessKeyId, SecretAccessKey); // пакую ключі в об'єкт облікових даних
            _s3Client = new AmazonS3Client(credentials, BucketRegion);              // прив'язую клієнт до конкретного регіону

            Loaded += MainWindow_Loaded; // коли вікно повністю завантажилось — підтягую список файлів із S3
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadFilesAsync(); // одразу при відкритті вікна заповнюю список — юзер відразу бачить що є в бакеті
        }

        private async Task LoadFilesAsync()
        {
            // блокую кнопки одразу, щоб юзер не міг натиснути двічі поки список ще грузиться
            SetButtonsEnabled(false);

            try
            {
                // чищу перед кожним оновленням, інакше при повторному рефреші дублікати накопичуватимуться
                FilesListBox.Items.Clear();

                var request = new ListObjectsV2Request // V2 — рекомендований API, V1 вже застарілий
                {
                    BucketName = BucketName // кажу S3 який бакет мене цікавить
                };

                var response = await _s3Client.ListObjectsV2Async(request); // відправляю запит і чекаю відповіді

                foreach (var s3Object in response.S3Objects) // перебираю всі об'єкти що повернув S3
                {
                    // S3 може повернути порожній ключ якщо є "папка" без файлів — фільтрую щоб не смітити в списку
                    if (!string.IsNullOrWhiteSpace(s3Object.Key))
                    {
                        FilesListBox.Items.Add(s3Object.Key); // додаю ключ файлу у ListBox на екрані
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Помилка завантаження списку файлів: {ex.Message}", "S3", MessageBoxButton.OK, MessageBoxImage.Error); // показую юзеру що пішло не так
            }
            finally
            {
                SetButtonsEnabled(true); // розблоковую кнопки у будь-якому випадку — навіть якщо була помилка
            }
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadFilesAsync(); // просто перезапускаю завантаження — вся логіка вже в LoadFilesAsync
        }

        private async void UploadButton_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog(); // стандартний системний діалог вибору файлу
            if (openFileDialog.ShowDialog() != true)   // якщо юзер натиснув Cancel або закрив діалог — виходжу
            {
                return;
            }

            SetButtonsEnabled(false); // блокую кнопки до завершення завантаження

            try
            {
                var filePath = openFileDialog.FileName; // повний локальний шлях до обраного файлу
                // беру тільки ім'я файлу як ключ — не хочу зберігати весь локальний шлях у бакеті
                var key = Path.GetFileName(filePath);

                // стримую файл прямо в запит — не завантажую весь вміст у RAM одразу
                await using var fileStream = File.OpenRead(filePath);

                var request = new PutObjectRequest // формую запит на запис об'єкта в S3
                {
                    BucketName = BucketName,  // куди кладу
                    Key = key,                // під яким ім’ям буде лежати в бакеті
                    InputStream = fileStream  // що кладу — стрім файлу, не масив байт
                };

                await _s3Client.PutObjectAsync(request); // відправляю файл у S3, чекаю підтвердження

                MessageBox.Show("Файл успішно завантажено.", "S3", MessageBoxButton.OK, MessageBoxImage.Information); // повідомляю юзера про успіх
                // finally тут не потрібен — кнопки розблокує LoadFilesAsync у своєму finally
                await LoadFilesAsync(); // оновлюю список щоб новий файл одразу з'явився
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Помилка завантаження файлу: {ex.Message}", "S3", MessageBoxButton.OK, MessageBoxImage.Error); // показую деталі помилки
                SetButtonsEnabled(true); // LoadFilesAsync не викликався — розблоковую кнопки вручну
            }
        }

        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            if (FilesListBox.SelectedItem is not string key || string.IsNullOrWhiteSpace(key)) // перевіряю чи юзер взагалі вибрав щось у списку
            {
                MessageBox.Show("Оберіть файл зі списку.", "S3", MessageBoxButton.OK, MessageBoxImage.Warning); // нагадую що спочатку треба вибрати файл
                return;
            }

            var saveDialog = new SaveFileDialog // системний діалог «Зберегти як»
            {
                FileName = Path.GetFileName(key) // підставляю ім'я файлу як підказку, щоб юзер не вводив вручну
            };

            if (saveDialog.ShowDialog() != true) // якщо юзер відмінив — нічого не роблю
            {
                return;
            }

            SetButtonsEnabled(false); // блокую кнопки до завершення скачування

            try
            {
                var request = new GetObjectRequest // формую запит на отримання об'єкта з S3
                {
                    BucketName = BucketName, // з якого бакету беру
                    Key = key                // який конкретно файл хочу
                };

                using var response = await _s3Client.GetObjectAsync(request); // отримую відповідь — тіло файлу ще не в RAM, це стрім
                // стримую відповідь прямо на диск; false — перезаписати файл, не дописувати в кінець
                await response.WriteResponseStreamToFileAsync(saveDialog.FileName, false, CancellationToken.None);

                MessageBox.Show("Файл успішно завантажено на комп'ютер.", "S3", MessageBoxButton.OK, MessageBoxImage.Information); // повідомляю юзера про успіх
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Помилка скачування файлу: {ex.Message}", "S3", MessageBoxButton.OK, MessageBoxImage.Error); // показую деталі помилки
            }
            finally
            {
                SetButtonsEnabled(true); // розблоковую кнопки у будь-якому випадку
            }
        }

        private void SetButtonsEnabled(bool enabled) // один метод щоб не повторювати три рядки в кожному обробнику
        {
            RefreshButton.IsEnabled = enabled;  // кнопка «Оновити»
            UploadButton.IsEnabled = enabled;   // кнопка «Завантажити»
            DownloadButton.IsEnabled = enabled; // кнопка «Скачати»
        }
    }
}