using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Media;

namespace Astroport.Ui;

/// <summary>A line of text to write in.</summary>
public sealed class Field : TextBox
{
    protected override Type StyleKeyOverride => typeof(TextBox);

    public Field(string hint, double size = 16)
    {
        FontFamily = Look.Body;
        FontSize = size;
        FontWeight = FontWeight.Medium;
        Foreground = Look.Text;
        CaretBrush = Look.Accent;
        SelectionBrush = Look.Fill(Look.Vermilion, 0.45);
        SelectionForegroundBrush = Look.Text;
        FocusAdorner = null;
        Watermark = hint;
        Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Ibeam);
        Template = new FuncControlTemplate<Field>((box, scope) =>
        {
            var ghost = Look.Words("", size, FontWeight.Medium, Look.Faint);
            ghost.Bind(TextBlock.TextProperty, box.GetObservable(WatermarkProperty));
            ghost.IsHitTestVisible = false;
            void Hint() => ghost.IsVisible = string.IsNullOrEmpty(box.Text);
            box.TextChanged += (_, _) => Hint();
            Hint();
            var presenter = new TextPresenter
            {
                Name = "PART_TextPresenter", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                [!!TextPresenter.TextProperty] = box[!!TextBox.TextProperty],
                [!!TextPresenter.CaretIndexProperty] = box[!!TextBox.CaretIndexProperty],
                [!!TextPresenter.SelectionStartProperty] = box[!!TextBox.SelectionStartProperty],
                [!!TextPresenter.SelectionEndProperty] = box[!!TextBox.SelectionEndProperty],
                CaretBrush = box.CaretBrush, SelectionBrush = box.SelectionBrush, SelectionForegroundBrush = box.SelectionForegroundBrush,
                Foreground = box.Foreground,
            };
            return new Panel { Background = Brushes.Transparent, ClipToBounds = true, Children = { ghost, presenter.RegisterInNameScope(scope) } };
        });
    }
}
