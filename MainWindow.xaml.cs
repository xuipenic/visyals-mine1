
using Microsoft.Win32;
using MineVisuals.Services;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace MineVisuals;

public partial class MainWindow : Window
{
    private List<ModrinthHit> _hits = new();
    private string _gamePath = "";
    private bool _drawing;
    private string _profileDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MineVisuals", "profiles");

    public MainWindow()
    {
        InitializeComponent();
        var detected = MinecraftPaths.Detect();

        if (detected != null)
        {
            _gamePath = detected;
            PathBox.Text = detected;
        }

        DrawCrosshair();
        RefreshProfiles();
    }

    private void SetStatus(string s) => Footer.Text = s;

    private void Detect_Click(object sender, RoutedEventArgs e)
    {
        var p = MinecraftPaths.Detect();

        if (p == null)
        {
            MessageBox.Show("Автоматически найти папку не удалось. Выбери её вручную.", "MINE VISUALS");
            return;
        }

        _gamePath = p;
        PathBox.Text = p;
        PathStatus.Text = "Папка найдена.";
        SetStatus("Папка Minecraft обнаружена.");
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Выбери папку Minecraft" };

        if (d.ShowDialog() == true)
        {
            _gamePath = d.FolderName;
            PathBox.Text = _gamePath;
            PathStatus.Text = "Папка выбрана.";
        }
    }

    private bool EnsurePath()
    {
        _gamePath = PathBox.Text.Trim();

        if (Directory.Exists(_gamePath))
            return true;

        MessageBox.Show("Сначала укажи существующую папку Minecraft на вкладке «Главная».", "Папка не найдена");
        return false;
    }

    private string SelectedType() =>
        ((ComboBoxItem)TypeBox.SelectedItem).Tag.ToString()!;

    private async void Search_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetStatus("Ищу проекты на Modrinth...");

            var type = SelectedType() == "shader" ? "shader" : "resource";
            _hits = await ModrinthService.SearchAsync(SearchBox.Text.Trim(), type);

            ResultsGrid.ItemsSource = _hits;
            SetStatus($"Найдено проектов: {_hits.Count}");
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось выполнить поиск Modrinth:\n" + ex.Message);
            SetStatus("Ошибка поиска.");
        }
    }

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsurePath())
            return;

        if (ResultsGrid.SelectedItem is not ModrinthHit hit)
        {
            MessageBox.Show("Сначала выбери проект в списке.");
            return;
        }

        try
        {
            var type = SelectedType();
            var folder = MinecraftPaths.PackFolder(_gamePath, type == "shader");

            Directory.CreateDirectory(folder);

            var version = VersionBox.Text.Trim();
            var loader = ((ComboBoxItem)LoaderBox.SelectedItem).Tag.ToString()!;

            SetStatus("Скачиваю выбранный проект...");

            var temp = await ModrinthService.DownloadLatestAsync(hit.ProjectId, version, loader);

            if (temp == null)
            {
                MessageBox.Show("Не нашлась версия под выбранную версию игры и загрузчик. Попробуй другой загрузчик или версию.");
                return;
            }

            var dest = Path.Combine(folder, Path.GetFileName(temp).Split('_').Last());

            if (File.Exists(dest))
            {
                dest = Path.Combine(
                    folder,
                    Path.GetFileNameWithoutExtension(dest) + "_" +
                    DateTime.Now.ToString("yyyyMMddHHmmss") +
                    Path.GetExtension(dest));
            }

            File.Copy(temp, dest, true);
            File.Delete(temp);

            MessageBox.Show("Установлено:\n" + dest + "\n\nТеперь включи пак в настройках Minecraft.");

            RefreshPacks();
            SetStatus("Пак установлен.");
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка установки:\n" + ex.Message);
            SetStatus("Ошибка установки.");
        }
    }

    private bool IsShaderLibrary() =>
        ((ComboBoxItem)LibraryTypeBox.SelectedItem).Tag.ToString() == "shader";

    private void RefreshPacks()
    {
        if (!EnsurePathQuiet())
            return;

        var dir = MinecraftPaths.PackFolder(_gamePath, IsShaderLibrary());
        Directory.CreateDirectory(dir);

        PacksList.ItemsSource = Directory.GetFiles(dir)
            .Where(f =>
                Path.GetExtension(f).Equals(".zip", StringComparison.OrdinalIgnoreCase) ||
                Directory.Exists(f))
            .Select(Path.GetFileName)
            .OrderBy(x => x)
            .ToList();
    }

    private bool EnsurePathQuiet()
    {
        _gamePath = PathBox.Text.Trim();
        return Directory.Exists(_gamePath);
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshPacks();

    private void LibraryType_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
            RefreshPacks();
    }

    private void OpenPacks_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsurePath())
            return;

        var dir = MinecraftPaths.PackFolder(_gamePath, IsShaderLibrary());
        Directory.CreateDirectory(dir);

        System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("explorer.exe", dir)
            {
                UseShellExecute = true
            });
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsurePath() || PacksList.SelectedItem is not string name)
            return;

        var path = Path.Combine(
            MinecraftPaths.PackFolder(_gamePath, IsShaderLibrary()),
            name);

        if (MessageBox.Show($"Удалить {name}?", "Подтверждение",
            MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            return;

        if (Directory.Exists(path))
            Directory.Delete(path, true);
        else if (File.Exists(path))
            File.Delete(path);

        RefreshPacks();
        SetStatus("Пак удалён.");
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsurePath())
            return;

        var dlg = new OpenFileDialog
        {
            Filter = "ZIP архивы (*.zip)|*.zip",
            Title = "Импортировать пак"
        };

        if (dlg.ShowDialog() != true)
            return;

        try
        {
            using (ZipFile.OpenRead(dlg.FileName)) { }

            var dir = MinecraftPaths.PackFolder(_gamePath, IsShaderLibrary());
            Directory.CreateDirectory(dir);

            var dest = Path.Combine(dir, Path.GetFileName(dlg.FileName));

            if (File.Exists(dest))
                dest = Path.Combine(dir,
                    Path.GetFileNameWithoutExtension(dest) + "_" +
                    DateTime.Now.Ticks + ".zip");

            File.Copy(dlg.FileName, dest);

            RefreshPacks();
            SetStatus("ZIP импортирован.");
        }
        catch (Exception ex)
        {
            MessageBox.Show("Архив не удалось прочитать:\n" + ex.Message);
        }
    }

    private string CrosshairColor()
    {
        if (ColorBox.SelectedItem is ComboBoxItem item && item.Tag is string s)
            return s;

        return "#48E58B";
    }

    private void CrosshairChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsInitialized)
            DrawCrosshair();
    }

    private void CrosshairSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IsInitialized)
            DrawCrosshair();
    }

    private void DrawCrosshair()
    {
        if (CrosshairCanvas == null)
            return;

        CrosshairCanvas.Children.Clear();
        CrosshairCanvas.UpdateLayout();

        double w = Math.Max(CrosshairCanvas.ActualWidth, 420);
        double h = Math.Max(CrosshairCanvas.ActualHeight, 300);

        double cx = w / 2;
        double cy = h / 2;
        double size = SizeSlider.Value;
        double thick = ThicknessSlider.Value;
        double gap = GapSlider.Value;

        var brush = new SolidColorBrush(
            (Color)ColorConverter.ConvertFromString(CrosshairColor()));

        void Bar(double x, double y, double bw, double bh)
        {
            var r = new Rectangle
            {
                Width = bw,
                Height = bh,
                Fill = brush
            };

            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, y);
            CrosshairCanvas.Children.Add(r);
        }

        Bar(cx - thick / 2, cy - gap - size, thick, size);
        Bar(cx - thick / 2, cy + gap, thick, size);
        Bar(cx - gap - size, cy - thick / 2, size, thick);
        Bar(cx + gap, cy - thick / 2, size, thick);
    }

    private void ExportPng_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PNG (*.png)|*.png",
            FileName = "mine-visuals-crosshair.png"
        };

        if (dlg.ShowDialog() != true)
            return;

        int canvas = 128;
        var visual = new DrawingVisual();

        using (var dc = visual.RenderOpen())
        {
            var b = new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString(CrosshairColor()));

            double s = SizeSlider.Value;
            double t = ThicknessSlider.Value;
            double g = GapSlider.Value;
            double c = canvas / 2.0;

            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, canvas, canvas));
            dc.DrawRectangle(b, null, new Rect(c - t / 2, c - g - s, t, s));
            dc.DrawRectangle(b, null, new Rect(c - t / 2, c + g, t, s));
            dc.DrawRectangle(b, null, new Rect(c - g - s, c - t / 2, s, t));
            dc.DrawRectangle(b, null, new Rect(c + g, c - t / 2, s, t));
        }

        var bmp = new RenderTargetBitmap(canvas, canvas, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);

        using var fs = File.Create(dlg.FileName);

        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        enc.Save(fs);

        SetStatus("PNG прицела сохранён.");
    }

    private void ExportPack_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "ZIP архив (*.zip)|*.zip",
            FileName = "MineVisuals-Crosshair-Pack.zip"
        };

        if (dlg.ShowDialog() != true)
            return;

        string temp = Path.Combine(
            Path.GetTempPath(),
            "mv_pack_" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(
            Path.Combine(temp, "assets", "minecraft", "textures", "gui"));

        var png = Path.Combine(
            temp, "assets", "minecraft", "textures", "gui", "icons.png");

        int canvas = 256;
        var visual = new DrawingVisual();

        using (var dc = visual.RenderOpen())
        {
            var b = new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString(CrosshairColor()));

            double s = SizeSlider.Value * 2;
            double t = ThicknessSlider.Value * 2;
            double g = GapSlider.Value * 2;
            double c = canvas / 2.0;

            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, canvas, canvas));
            dc.DrawRectangle(b, null, new Rect(c - t / 2, c - g - s, t, s));
            dc.DrawRectangle(b, null, new Rect(c - t / 2, c + g, t, s));
            dc.DrawRectangle(b, null, new Rect(c - g - s, c - t / 2, s, t));
            dc.DrawRectangle(b, null, new Rect(c + g, c - t / 2, s, t));
        }

        var bmp = new RenderTargetBitmap(canvas, canvas, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);

        using (var fs = File.Create(png))
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            enc.Save(fs);
        }

        File.WriteAllText(
            Path.Combine(temp, "pack.mcmeta"),
            "{\"pack\":{\"pack_format\":34,\"description\":\"MINE VISUALS custom crosshair\"}}");

        if (File.Exists(dlg.FileName))
            File.Delete(dlg.FileName);

        ZipFile.CreateFromDirectory(temp, dlg.FileName);
        Directory.Delete(temp, true);

        MessageBox.Show(
            "ZIP создан. Внимание: это базовый шаблон пака; путь и формат текстуры прицела могут отличаться между версиями Minecraft. Проверь в своей версии.");

        SetStatus("ZIP resource pack создан.");
    }

    private void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_profileDir);

        var data = new
        {
            Color = CrosshairColor(),
            Size = SizeSlider.Value,
            Thickness = ThicknessSlider.Value,
            Gap = GapSlider.Value,
            GamePath = PathBox.Text
        };

        var name = string.Join("_",
            ProfileNameBox.Text.Split(Path.GetInvalidFileNameChars()));

        if (string.IsNullOrWhiteSpace(name))
            name = "Profile";

        File.WriteAllText(
            Path.Combine(_profileDir, name + ".json"),
            JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));

        RefreshProfiles();
        SetStatus("Профиль сохранён.");
    }

    private void RefreshProfiles()
    {
        Directory.CreateDirectory(_profileDir);

        ProfilesList.ItemsSource = Directory.GetFiles(_profileDir, "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(x => x)
            .ToList();
    }

    private void LoadProfile_Click(object sender, RoutedEventArgs e)
    {
        if (ProfilesList.SelectedItem is not string name)
        {
            MessageBox.Show("Выбери профиль.");
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(_profileDir, name + ".json")));

            var r = doc.RootElement;

            PathBox.Text = r.GetProperty("GamePath").GetString() ?? "";

            var color = r.GetProperty("Color").GetString();

            for (int i = 0; i < ColorBox.Items.Count; i++)
            {
                if (((ComboBoxItem)ColorBox.Items[i]).Tag.ToString() == color)
                    ColorBox.SelectedIndex = i;
            }

            SizeSlider.Value = r.GetProperty("Size").GetDouble();
            ThicknessSlider.Value = r.GetProperty("Thickness").GetDouble();
            GapSlider.Value = r.GetProperty("Gap").GetDouble();

            DrawCrosshair();
            SetStatus("Профиль загружен.");
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось загрузить профиль: " + ex.Message);
        }
    }
}
