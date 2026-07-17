using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Insait_Edit_ImageCreator.Services;

namespace Insait_Edit_ImageCreator;

public enum EditorTool
{
    Pencil,
    Eraser,
    Eyedropper,
    Bucket
}

public partial class ImageEditorWindow : Window
{
    private string _filePath = string.Empty;
    private WriteableBitmap? _canvasBitmap;
    private Bitmap? _originalImage;
    private EditorTool _currentTool = EditorTool.Pencil;
    private Color _currentColor = Colors.Black;
    private int _brushSize = 5;
    private bool _isDrawing = false;
    private Point _lastDrawPoint;
    private int _imageWidth = 512;
    private int _imageHeight = 512;
    
    public ImageEditorWindow()
    {
        InitializeComponent();
        ApplyLocalization();
        LocalizationService.LanguageChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(ApplyLocalization);
    }

    public ImageEditorWindow(string filePath)
    {
        InitializeComponent();
        _filePath = filePath;
        ApplyLocalization();
        LocalizationService.LanguageChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(ApplyLocalization);
        LoadImage();
    }

    private void ApplyLocalization()
    {
        var L = (Func<string, string>)LocalizationService.Get;
        ToolNameText.Text = L("ImageEditor.Tool.Pencil");
        var coordsLabel = this.FindControl<TextBlock>("CoordinatesLabel");
        if (coordsLabel != null) coordsLabel.Text = L("ImageEditor.CoordinatesLabel");
    }

    private void LoadImage()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                LoadEmptyCanvas();
                return;
            }

            var fileName = Path.GetFileName(_filePath);
            TitleText.Text = string.Format(LocalizationService.Get("ImageEditor.TitleWithFile"), fileName);
            Title = string.Format(LocalizationService.Get("ImageEditor.TitleWithFile"), fileName);
            FileNameText.Text = fileName;

            // Load PNG 
            using var stream = File.OpenRead(_filePath);
            _originalImage = new Bitmap(stream);
            
            _imageWidth = _originalImage.PixelSize.Width;
            _imageHeight = _originalImage.PixelSize.Height;
            
            // Create writeable bitmap for drawing overlay
            _canvasBitmap = new WriteableBitmap(
                new Avalonia.PixelSize(_imageWidth, _imageHeight),
                new Vector(96, 96));
            
            // Fill transparent for overlay
            FillTransparent();
            
            // Display original image in BaseImage
            BaseImage.Source = _originalImage;
            BaseImage.Width = _imageWidth;
            BaseImage.Height = _imageHeight;
            
            // Display drawing overlay on top
            DrawingOverlay.Source = _canvasBitmap;
            DrawingOverlay.Width = _imageWidth;
            DrawingOverlay.Height = _imageHeight;
            
            DrawingCanvas.Width = _imageWidth;
            DrawingCanvas.Height = _imageHeight;
            
            DimensionsText.Text = string.Format(LocalizationService.Get("ImageEditor.DimensionFormat"), _imageWidth, _imageHeight);
            UpdateColorPreview();
            
            Opened += (_, _) => CenterOnScreen();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to load image: {ex.Message}");
            LoadEmptyCanvas();
        }
    }
    
    private void FillTransparent()
    {
        if (_canvasBitmap == null) return;
        
        try
        {
            using var fb = _canvasBitmap.Lock();
            int total = fb.Size.Width * fb.Size.Height * 4;
            unsafe
            {
                var ptr = (byte*)fb.Address.ToPointer();
                for (int i = 0; i < total; i += 4)
                {
                    ptr[i] = 0;
                    ptr[i + 1] = 0;
                    ptr[i + 2] = 0;
                    ptr[i + 3] = 0;
                }
            }
        }
        catch { }
    }
    
    private void FillWhite()
    {
        if (_canvasBitmap == null) return;
        
        try
        {
            using var fb = _canvasBitmap.Lock();
            int total = fb.Size.Width * fb.Size.Height * 4;
            unsafe
            {
                var ptr = (byte*)fb.Address.ToPointer();
                for (int i = 0; i < total; i += 4)
                {
                    ptr[i] = 255;
                    ptr[i + 1] = 255;
                    ptr[i + 2] = 255;
                    ptr[i + 3] = 255;
                }
            }
        }
        catch { }
    }
    
    private void LoadEmptyCanvas()
    {
        _imageWidth = 512;
        _imageHeight = 512;
        
        _canvasBitmap = new WriteableBitmap(
            new Avalonia.PixelSize(_imageWidth, _imageHeight),
            new Vector(96, 96));
        
        // Fill white
        using (var fb = _canvasBitmap.Lock())
        {
            int totalPixels = fb.Size.Width * fb.Size.Height * 4;
            unsafe
            {
                var ptr = (byte*)fb.Address.ToPointer();
                for (int i = 0; i < totalPixels; i += 4)
                {
                    ptr[i] = 255;
                    ptr[i + 1] = 255;
                    ptr[i + 2] = 255;
                    ptr[i + 3] = 255;
                }
            }
        }
        
        BaseImage.Source = _canvasBitmap;
        BaseImage.Width = _imageWidth;
        BaseImage.Height = _imageHeight;
        DrawingCanvas.Width = _imageWidth;
        DrawingCanvas.Height = _imageHeight;
        
        DimensionsText.Text = string.Format(LocalizationService.Get("ImageEditor.DimensionFormat"), _imageWidth, _imageHeight);
        UpdateColorPreview();
        Opened += (_, _) => CenterOnScreen();
    }
    
    private void CenterOnScreen()
    {
        // Center in available space
        var scrollViewer = CanvasScrollViewer;
        if (scrollViewer.Bounds.Width > 0 && scrollViewer.Bounds.Height > 0)
        {
            var scaleX = (scrollViewer.Bounds.Width - 40) / _imageWidth;
            var scaleY = (scrollViewer.Bounds.Height - 40) / _imageHeight;
            var scale = Math.Min(scaleX, scaleY);
            scale = Math.Max(0.1, Math.Min(2.0, scale));
            
            BaseImage.Width = _imageWidth * scale;
            BaseImage.Height = _imageHeight * scale;
            DrawingCanvas.Width = _imageWidth * scale;
            DrawingCanvas.Height = _imageHeight * scale;
        }
    }

    private void FitToWindow()
    {
        CenterOnScreen();
    }

    private void UpdateColorPreview()
    {
        var preview = this.FindControl<Border>("ColorPreviewBorder");
        if (preview != null)
            preview.Background = new SolidColorBrush(_currentColor);
        ColorText.Text = $"#{_currentColor.A:X2}{_currentColor.R:X2}{_currentColor.G:X2}{_currentColor.B:X2}";
    }

    private void SetActiveTool(EditorTool tool)
    {
        _currentTool = tool;
        
        if (PencilBtn != null) PencilBtn.Classes.Remove("active");
        if (EraserBtn != null) EraserBtn.Classes.Remove("active");
        if (EyedropperBtn != null) EyedropperBtn.Classes.Remove("active");
        if (BucketBtn != null) BucketBtn.Classes.Remove("active");

        ToolNameText.Text = tool switch
        {
            EditorTool.Pencil => LocalizationService.Get("ImageEditor.Tool.Pencil"),
            EditorTool.Eraser => LocalizationService.Get("ImageEditor.Tool.Eraser"),
            EditorTool.Eyedropper => LocalizationService.Get("ImageEditor.Tool.Eyedropper"),
            EditorTool.Bucket => LocalizationService.Get("ImageEditor.Tool.Bucket"),
            _ => LocalizationService.Get("ImageEditor.Tool.Unknown")
        };

        switch (tool)
        {
            case EditorTool.Pencil:
                if (PencilBtn != null) PencilBtn.Classes.Add("active");
                break;
            case EditorTool.Eraser:
                if (EraserBtn != null) EraserBtn.Classes.Add("active");
                break;
            case EditorTool.Eyedropper:
                if (EyedropperBtn != null) EyedropperBtn.Classes.Add("active");
                break;
            case EditorTool.Bucket:
                if (BucketBtn != null) BucketBtn.Classes.Add("active");
                break;
        }
    }

    private void Pencil_Click(object? sender, RoutedEventArgs e) => SetActiveTool(EditorTool.Pencil);
    private void Eraser_Click(object? sender, RoutedEventArgs e) => SetActiveTool(EditorTool.Eraser);
    private void Eyedropper_Click(object? sender, RoutedEventArgs e) => SetActiveTool(EditorTool.Eyedropper);
    private void Bucket_Click(object? sender, RoutedEventArgs e) => SetActiveTool(EditorTool.Bucket);

    private async void ColorPicker_Click(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null) return;

        var color = await ShowColorPickerDialogAsync();
        if (color.HasValue)
        {
            _currentColor = color.Value;
            UpdateColorPreview();
        }
    }

    private Task<Color?> ShowColorPickerDialogAsync()
    {
        var tcs = new TaskCompletionSource<Color?>();
        
        var L = (Func<string, string>)LocalizationService.Get;

        var dialog = new Window
        {
            Title = L("ImageEditor.SelectColor"),
            Width = 320,
            Height = 400,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowDecorations = WindowDecorations.None,
            Background = new SolidColorBrush(Color.Parse("#FF2A2230")),
            CanResize = false
        };

        Color selectedColor = _currentColor;

        var grid = new Grid { RowDefinitions = new RowDefinitions("40,*,50"), Margin = new Thickness(12) };

        // Title bar
        var titleBar = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#FF1A1520")),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,40"),
                Children =
                {
                    new TextBlock { Text = L("ImageEditor.SelectColor"), Foreground = Brushes.White, FontSize = 14, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Thickness(8,0,0,0) },
                    new Button { Content = "✕", Background = Brushes.Transparent, Foreground = Brushes.White, BorderThickness = new Thickness(0), Name = "CloseBtn" }
                }
            }
        };
        Grid.SetRow(titleBar, 0);
        grid.Children.Add(titleBar);

        // Color panel
        var colorPanel = new StackPanel { Margin = new Thickness(0, 12, 0, 12) };
        
        var previewBorder = new Border { Width = 60, Height = 60, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, 
            Background = new SolidColorBrush(selectedColor), BorderBrush = new SolidColorBrush(Color.Parse("#FF3E3050")), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(0,0,0,16) };
        colorPanel.Children.Add(previewBorder);

        void AddSlider(string label, int val, Action<int> setter)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("20,*,40") };
            row.Children.Add(new TextBlock { Text = label, Foreground = Brushes.White, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            var slider = new Slider { Minimum = 0, Maximum = 255, Value = val };
            slider.PropertyChanged += (s, args) => { if (args.Property.Name == nameof(Slider.Value)) { setter((int)slider.Value); previewBorder.Background = new SolidColorBrush(selectedColor); } };
            Grid.SetColumn(slider, 1);
            row.Children.Add(slider);
            var valText = new TextBlock { Text = val.ToString(), Foreground = Brushes.White, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Width = 35, TextAlignment = Avalonia.Media.TextAlignment.Right };
            Grid.SetColumn(valText, 2);
            row.Children.Add(valText);
            colorPanel.Children.Add(row);
        }

        AddSlider(L("ImageEditor.SliderR"), selectedColor.R, v => selectedColor = Color.FromArgb(selectedColor.A, (byte)v, selectedColor.G, selectedColor.B));
        AddSlider(L("ImageEditor.SliderG"), selectedColor.G, v => selectedColor = Color.FromArgb(selectedColor.A, selectedColor.R, (byte)v, selectedColor.B));
        AddSlider(L("ImageEditor.SliderB"), selectedColor.B, v => selectedColor = Color.FromArgb(selectedColor.A, selectedColor.R, selectedColor.G, (byte)v));
        AddSlider(L("ImageEditor.SliderA"), selectedColor.A, v => selectedColor = Color.FromArgb((byte)v, selectedColor.R, selectedColor.G, selectedColor.B));

        Grid.SetRow(colorPanel, 1);
        grid.Children.Add(colorPanel);

        // Buttons
        var btnPanel = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, Spacing = 8 };
        var cancelBtn = new Button { Content = L("ImageEditor.Cancel"), Width = 80, Background = new SolidColorBrush(Color.Parse("#FF3E3050")), Foreground = Brushes.White };
        var okBtn = new Button { Content = L("ImageEditor.OK"), Width = 80, Background = new SolidColorBrush(Color.Parse("#FF4CAF50")), Foreground = Brushes.White };
        btnPanel.Children.Add(cancelBtn);
        btnPanel.Children.Add(okBtn);
        Grid.SetRow(btnPanel, 2);
        grid.Children.Add(btnPanel);

        dialog.Content = grid;
        cancelBtn.Click += (s, e) => { dialog.Close(); tcs.TrySetResult(null); };
        okBtn.Click += (s, e) => { dialog.Close(); tcs.TrySetResult(selectedColor); };
        dialog.FindControl<Button>("CloseBtn")?.Click += (s, e) => { dialog.Close(); tcs.TrySetResult(null); };
        dialog.ShowDialog(this);
        return tcs.Task;
    }

    private void Canvas_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_canvasBitmap == null) return;

        var point = e.GetCurrentPoint(DrawingCanvas);
        if (!point.Properties.IsLeftButtonPressed) return;

        var pos = point.Position;
        
        // Convert to image coordinates
        double scaleX = _imageWidth / DrawingCanvas.Bounds.Width;
        double scaleY = _imageHeight / DrawingCanvas.Bounds.Height;
        int x = (int)(pos.X * scaleX);
        int y = (int)(pos.Y * scaleY);

        if (x < 0 || y < 0 || x >= _imageWidth || y >= _imageHeight) return;

        _brushSize = Math.Max(1, (int)BrushSizeInput.Value);

        if (_currentTool == EditorTool.Eyedropper)
        {
            PickColor(x, y);
            return;
        }

        if (_currentTool == EditorTool.Bucket)
        {
            FloodFill(x, y, _currentColor);
            return;
        }

        _isDrawing = true;
        _lastDrawPoint = new Point(x, y);
        
        // Draw immediately
        DrawAtPoint(x, y);
    }

    private void Canvas_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isDrawing || _canvasBitmap == null) return;

        var point = e.GetCurrentPoint(DrawingCanvas);
        var pos = point.Position;
        
        double scaleX = _imageWidth / DrawingCanvas.Bounds.Width;
        double scaleY = _imageHeight / DrawingCanvas.Bounds.Height;
        int x = (int)(pos.X * scaleX);
        int y = (int)(pos.Y * scaleY);

        if (x < 0 || y < 0 || x >= _imageWidth || y >= _imageHeight) return;

        CoordsText.Text = $"{x}, {y}";
        
        DrawLine((int)_lastDrawPoint.X, (int)_lastDrawPoint.Y, x, y);
        _lastDrawPoint = new Point(x, y);
    }

    private void Canvas_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _isDrawing = false;
    }

    private void Canvas_PointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _isDrawing = false;
    }

    private void DrawAtPoint(int x, int y)
    {
        if (_canvasBitmap == null) return;

        try
        {
            using var fb = _canvasBitmap.Lock();
            int halfBrush = _brushSize / 2;
            
            unsafe
            {
                for (int dx = -halfBrush; dx <= halfBrush; dx++)
                {
                    for (int dy = -halfBrush; dy <= halfBrush; dy++)
                    {
                        int px = x + dx;
                        int py = y + dy;
                        if (px < 0 || py < 0 || px >= fb.Size.Width || py >= fb.Size.Height) continue;
                        
                        IntPtr pixel = fb.Address + (py * fb.Size.Width + px) * 4;
                        var ptr = (byte*)pixel.ToPointer();
                        
                        if (_currentTool == EditorTool.Eraser)
                        {
                            ptr[0] = 255;
                            ptr[1] = 255;
                            ptr[2] = 255;
                            ptr[3] = 255;
                        }
                        else
                        {
                            ptr[0] = _currentColor.B;
                            ptr[1] = _currentColor.G;
                            ptr[2] = _currentColor.R;
                            ptr[3] = _currentColor.A;
                        }
                    }
                }
            }
            
            // Force redraw
            BaseImage.InvalidateVisual();
        }
        catch { }
    }

    private void DrawLine(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;

        while (true)
        {
            DrawAtPoint(x0, y0);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 > -dy) { err -= dy; x0 += sx; }
            if (e2 < dx) { err += dx; y0 += sy; }
        }
    }

    private Color GetPixelColor(int x, int y)
    {
        if (_canvasBitmap == null) return Colors.Transparent;
        
        try
        {
            using var fb = _canvasBitmap.Lock();
            if (x < 0 || y < 0 || x >= fb.Size.Width || y >= fb.Size.Height) return Colors.Transparent;
            
            IntPtr pixel = fb.Address + (y * fb.Size.Width + x) * 4;
            unsafe
            {
                var ptr = (byte*)pixel.ToPointer();
                return Color.FromArgb(ptr[3], ptr[2], ptr[1], ptr[0]);
            }
        }
        catch { return Colors.Transparent; }
    }

    private void SetPixelColor(int x, int y, Color color)
    {
        if (_canvasBitmap == null) return;
        
        try
        {
            using var fb = _canvasBitmap.Lock();
            if (x < 0 || y < 0 || x >= fb.Size.Width || y >= fb.Size.Height) return;
            
            IntPtr pixel = fb.Address + (y * fb.Size.Width + x) * 4;
            unsafe
            {
                var ptr = (byte*)pixel.ToPointer();
                ptr[0] = color.B;
                ptr[1] = color.G;
                ptr[2] = color.R;
                ptr[3] = color.A;
            }
        }
        catch { }
    }

    private void PickColor(int x, int y)
    {
        _currentColor = GetPixelColor(x, y);
        UpdateColorPreview();
        SetActiveTool(EditorTool.Pencil);
    }

    private void FloodFill(int startX, int startY, Color fillColor)
    {
        if (_canvasBitmap == null) return;

        var targetColor = GetPixelColor(startX, startY);
        if (targetColor == fillColor) return;

        var visited = new bool[_imageWidth, _imageHeight];
        var queue = new Queue<(int x, int y)>();
        queue.Enqueue((startX, startY));

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            if (x < 0 || x >= _imageWidth || y < 0 || y >= _imageHeight) continue;
            if (visited[x, y]) continue;

            var currentColor = GetPixelColor(x, y);
            if (!ColorsEqual(currentColor, targetColor)) continue;

            visited[x, y] = true;
            SetPixelColor(x, y, fillColor);

            queue.Enqueue((x + 1, y));
            queue.Enqueue((x - 1, y));
            queue.Enqueue((x, y + 1));
            queue.Enqueue((x, y - 1));
        }
        
        BaseImage.InvalidateVisual();
    }

    private bool ColorsEqual(Color a, Color b) => a.A == b.A && a.R == b.R && a.G == b.G && a.B == b.B;

    private async void Save_Click(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.StorageProvider == null) return;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = LocalizationService.Get("ImageEditor.SaveDialogTitle"),
            DefaultExtension = "png",
            SuggestedFileName = "edited_image.png",
            FileTypeChoices = new[] { new FilePickerFileType("PNG Image") { Patterns = new[] { "*.png" } } }
        });
        if (file == null) return;
        
        string outputPath = file.Path.LocalPath;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            
            using var result = CreateCompositeBitmap();
            if (result != null)
            {
                await using var fs = File.Create(outputPath);
                result.Save(fs);
                
                TitleText.Text = string.Format(LocalizationService.Get("ImageEditor.SavedStatus"), Path.GetFileName(outputPath));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to save: {ex.Message}");
        }
    }
    
    private Bitmap? CreateCompositeBitmap()
    {
        try
        {
            // Simple approach: add container to the visible canvas panel temporarily
            // This ensures rendering happens in a proper visual tree
            
            var container = new Grid { Width = _imageWidth, Height = _imageHeight };
            
            // Add original as bottom (if exists)
            if (_originalImage != null)
            {
                var origImg = new Image
                {
                    Source = _originalImage,
                    Width = _imageWidth,
                    Height = _imageHeight
                };
                container.Children.Add(origImg);
            }
            else
            {
                var whiteBg = new Border
                {
                    Width = _imageWidth,
                    Height = _imageHeight,
                    Background = Brushes.White
                };
                container.Children.Add(whiteBg);
            }
            
            // Add drawing overlay on top
            if (_canvasBitmap != null)
            {
                var drawImg = new Image
                {
                    Source = _canvasBitmap,
                    Width = _imageWidth,
                    Height = _imageHeight
                };
                container.Children.Add(drawImg);
            }
            
            // Add to the visible canvas panel temporarily for proper rendering
            var canvasPanel = this.FindControl<Panel>("CanvasPanel");
            if (canvasPanel != null)
            {
                // Save current sources
                var savedBase = BaseImage.Source;
                var savedOverlay = this.FindControl<Image>("DrawingOverlay")?.Source;
                
                // Temporarily replace with our composite
                canvasPanel.Children.Clear();
                canvasPanel.Children.Add(container);
                
                // Force layout
                container.Measure(new Size(_imageWidth, _imageHeight));
                container.Arrange(new Rect(0, 0, _imageWidth, _imageHeight));
                
                // Render
                using var rtb = new RenderTargetBitmap(
                    new Avalonia.PixelSize(_imageWidth, _imageHeight),
                    new Vector(96, 96));
                rtb.Render(container);
                
                // Restore original
                BaseImage.Source = savedBase;
                if (savedOverlay != null && this.FindControl<Image>("DrawingOverlay") != null)
                    this.FindControl<Image>("DrawingOverlay")!.Source = savedOverlay;
                
                // Save to stream
                using var outputStream = new MemoryStream();
                rtb.Save(outputStream);
                outputStream.Position = 0;
                return new Bitmap(outputStream);
            }
            
            // Fallback: just save original or white
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Composite failed: {ex.Message}");
            return null;
        }
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
    }

    private void Minimize_Click(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeRestore_Click(object? sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object? sender, RoutedEventArgs e) { _canvasBitmap?.Dispose(); _originalImage?.Dispose(); Close(); }
}