using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PicoKeyRepeaterControl.Controls;

public partial class NumericUpDown : UserControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(decimal), typeof(NumericUpDown),
        new FrameworkPropertyMetadata(0m,
            FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            OnValueChanged, CoerceValue));

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(decimal), typeof(NumericUpDown),
        new PropertyMetadata(0m, OnRangeChanged));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(decimal), typeof(NumericUpDown),
        new PropertyMetadata(100m, OnRangeChanged));

    public static readonly DependencyProperty IncrementProperty = DependencyProperty.Register(
        nameof(Increment), typeof(decimal), typeof(NumericUpDown),
        new PropertyMetadata(1m));

    public static readonly RoutedEvent ValueChangedEvent = EventManager.RegisterRoutedEvent(
        nameof(ValueChanged), RoutingStrategy.Bubble,
        typeof(RoutedPropertyChangedEventHandler<decimal>), typeof(NumericUpDown));

    public decimal Value
    {
        get => (decimal)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public decimal Minimum
    {
        get => (decimal)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public decimal Maximum
    {
        get => (decimal)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public decimal Increment
    {
        get => (decimal)GetValue(IncrementProperty);
        set => SetValue(IncrementProperty, value);
    }

    public event RoutedPropertyChangedEventHandler<decimal> ValueChanged
    {
        add => AddHandler(ValueChangedEvent, value);
        remove => RemoveHandler(ValueChangedEvent, value);
    }

    public new bool IsKeyboardFocusWithin => _text.IsKeyboardFocused || base.IsKeyboardFocusWithin;

    public NumericUpDown()
    {
        InitializeComponent();
        UpdateText();
    }

    private static object CoerceValue(DependencyObject d, object baseValue)
    {
        var nud = (NumericUpDown)d;
        var v = (decimal)baseValue;
        if (v < nud.Minimum) v = nud.Minimum;
        if (v > nud.Maximum) v = nud.Maximum;
        return v;
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var nud = (NumericUpDown)d;
        nud.UpdateText();
        nud.RaiseEvent(new RoutedPropertyChangedEventArgs<decimal>(
            (decimal)e.OldValue, (decimal)e.NewValue, ValueChangedEvent));
    }

    private static void OnRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        d.CoerceValue(ValueProperty);
    }

    private void UpdateText()
    {
        if (_text == null) return;
        string s = Value.ToString(CultureInfo.CurrentCulture);
        if (_text.Text != s) _text.Text = s;
    }

    private void CommitText()
    {
        if (decimal.TryParse(_text.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var v))
            Value = v;
        else
            UpdateText();
    }

    private void Text_LostFocus(object sender, RoutedEventArgs e) => CommitText();

    private void Text_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitText();
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            Step(+1);
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            Step(-1);
            e.Handled = true;
        }
    }

    private void Text_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_text.IsKeyboardFocused) return;
        Step(e.Delta > 0 ? +1 : -1);
        e.Handled = true;
    }

    private void Up_Click(object sender, RoutedEventArgs e) => Step(+1);
    private void Down_Click(object sender, RoutedEventArgs e) => Step(-1);

    private void Step(int sign)
    {
        Value = Value + sign * Increment;
    }
}
