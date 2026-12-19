using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using D47.App.Theming;
using D47.Core.Interface;
using D47.Core.Stories;

namespace D47.App.Panel;

/// <summary>
/// A picture kept in <c>data\pictures</c>, drawn at most <c>size</c> pixels wide, with Change picture and Use the
/// default buttons and a status line. With no picture name the buttons are disabled and the status says
/// <c>unsetStatus</c>. A <see cref="Block"/> is a square picture at the left, then its heading, Change picture and the status.
/// </summary>
public sealed class PictureChooser : StackPanel
{
    private readonly SpeakerPictures _pictures;
    private readonly string? _picture;
    private readonly double _size;
    private readonly Control[] _beside;
    private readonly string? _unsetStatus;

    public const double CompactSize = 120;

    private readonly bool _compact;
    private readonly Control[] _heading;

    /// <summary><paramref name="beside"/> controls are placed in the buttons' row.</summary>
    public PictureChooser(SpeakerPictures pictures, string? picture, double size, string? unsetStatus = null, params Control[] beside)
        : this(pictures, picture, size, unsetStatus, beside, compact: false, [])
    {
    }

    private PictureChooser(SpeakerPictures pictures, string? picture, double size, string? unsetStatus, Control[] beside, bool compact, Control[] heading)
    {
        ArgumentNullException.ThrowIfNull(pictures);
        _compact = compact;
        _heading = heading;

        _pictures = pictures;
        _picture = picture;
        _size = size;
        _unsetStatus = unsetStatus;
        _beside = beside;
        Spacing = 6;
        Build();
    }

    /// <summary>A block on a slab: the picture 120 square, then <paramref name="heading"/>, Change picture and its status.</summary>
    public static PictureChooser Block(SpeakerPictures pictures, string? picture, params Control[] heading)
    {
        var block = new PictureChooser(pictures, picture, CompactSize, null, [], compact: true, heading) { Spacing = 0 };
        ThemeInk.Bind(block, Avalonia.Controls.Panel.BackgroundProperty, ThemeManager.SlabKey);
        return block;
    }

    private void Build()
    {
        var pictures = _pictures;
        var picture = _picture;
        var holder = this;
        var beside = _beside;

        holder.Children.Clear();

        var image = (Image?)null;

        if (pictures.Find(picture) is { } file)
        {
            try
            {
                using var bytes = new MemoryStream(pictures.Files.ReadBytes(file) ?? throw new FileNotFoundException("The picture is gone.", file));
                image = new Image
                {
                    Source = new Bitmap(bytes),
                    MaxWidth = _compact ? CompactSize : _size,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                };

                if (_compact)
                {
                    image.Width = image.Height = CompactSize;
                }

                SpeakerPictureViewer.Enlarges(image, pictures, picture);

                if (!_compact)
                {
                    holder.Children.Add(image);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                if (!_compact)
                {
                    holder.Children.Add(AdventuresPage.Muted("The picture could not be read."));
                }
            }
        }

        var status = AdventuresPage.Text(picture is null ? _unsetStatus ?? string.Empty : string.Empty, TypeScale.Small, ThemeManager.GreyKey);
        var change = new Button { Content = "Change picture", IsEnabled = picture is not null };
        var restore = new Button { Content = "Use the default", IsEnabled = picture is not null && pictures.IsChosen(picture), IsVisible = !_compact };

        change.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
            {
                status.Text = "No file picker here.";
                return;
            }

            var picked = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose a picture",
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Pictures") { Patterns = PictureImport.Patterns }],
            });

            if (picked.Count == 0)
            {
                return;
            }

            change.IsEnabled = false;
            string? refusal;

            try
            {
                await using var stream = await picked[0].OpenReadAsync();
                var name = picked[0].Name;
                refusal = await Task.Run(() => PictureImport.Save(pictures.Files, stream, name, pictures.Chosen(picture!)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                refusal = $"The picture could not be saved: {ex.Message}";
            }

            if (refusal is not null)
            {
                change.IsEnabled = true;
                status.Text = refusal;
                return;
            }

            Build();
        };

        restore.Click += (_, _) =>
        {
            try
            {
                pictures.UseDefault(picture!);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                status.Text = $"Your picture could not be removed: {ex.Message}";
                return;
            }

            Build();
        };

        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 6,
            Children = { change, restore },
        };

        foreach (var control in beside)
        {
            (control.Parent as Avalonia.Controls.Panel)?.Children.Remove(control);
            buttons.Children.Add(control);
        }

        if (!_compact)
        {
            holder.Children.Add(buttons);
            holder.Children.Add(status);
            return;
        }

        var text = new StackPanel { Spacing = 4, Margin = new Thickness(14, 10, 14, 8) };

        foreach (var control in _heading)
        {
            (control.Parent as Avalonia.Controls.Panel)?.Children.Remove(control);
            text.Children.Add(control);
        }

        buttons.Margin = new Thickness(0, 4, 0, 0);
        text.Children.Add(buttons);
        text.Children.Add(status);

        var square = new Border { Width = CompactSize, Height = CompactSize, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, Child = image };
        ThemeInk.Bind(square, Border.BackgroundProperty, ThemeManager.BarKey);

        var block = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        Grid.SetColumn(text, 1);
        block.Children.Add(square);
        block.Children.Add(text);
        holder.Children.Add(block);
    }
}
