using System.Windows.Forms;

namespace LaserSend;

/// <summary>A number box that shows its unit after the number, as LightBurn's do: "50 mm/s".</summary>
internal sealed class NumberField : NumericUpDown
{
    private string _unit = "";

    public NumberField()
    {
        Width = 130;
        TextAlign = HorizontalAlignment.Right;
        Margin = new Padding(3, 3, 3, 3);
    }

    /// <summary>The number as a double. Setting it keeps it inside the limits.</summary>
    public double Number => (double)Value;

    /// <summary>Sets the unit, the limits, the decimals and the number together, so none of them trips over the others.</summary>
    public void Setup(string unit, double least, double most, int decimals, double step, double number)
    {
        _unit = unit;
        DecimalPlaces = decimals;
        Increment = (decimal)step;
        decimal low = Math.Round((decimal)least, decimals), high = Math.Round((decimal)most, decimals);
        decimal value = Math.Clamp(double.IsFinite(number) ? (decimal)Math.Clamp(number, -1e6, 1e6) : low, low, high);
        Minimum = Math.Min(low, Minimum);
        Maximum = high;
        Value = value;
        Minimum = low;
        UpdateEditText();
    }

    protected override void UpdateEditText()
    {
        if (UserEdit) ParseTyped();
        Text = Value.ToString("F" + DecimalPlaces) + (_unit.Length > 0 ? " " + _unit : "");
    }

    /// <summary>Reads what was typed, with or without the unit. Anything that is not a number puts the old one back.</summary>
    protected override void ValidateEditText()
    {
        ParseTyped();
        UpdateEditText();
    }

    private void ParseTyped()
    {
        string typed = Text.Trim();
        UserEdit = false;                       // first: setting Value would come back here
        if (_unit.Length > 0 && typed.EndsWith(_unit, StringComparison.OrdinalIgnoreCase)) typed = typed[..^_unit.Length].Trim();
        if (decimal.TryParse(typed, out decimal value)) Value = Math.Clamp(Math.Round(value, DecimalPlaces), Minimum, Maximum);
    }

    /// <summary>The base class refuses letters, and the unit has some.</summary>
    protected override void OnTextBoxKeyPress(object? source, KeyPressEventArgs e)
    {
        if (e.KeyChar == (char)Keys.Return)
        {
            ValidateEditText();
            e.Handled = true;
        }
    }
}
