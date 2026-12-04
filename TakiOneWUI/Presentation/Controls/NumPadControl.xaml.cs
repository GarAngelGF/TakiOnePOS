using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace TakiOneWUI.Presentation.Controls;

public sealed class GeneralChargeRequestedEventArgs : EventArgs
{
    public GeneralChargeRequestedEventArgs(decimal amount, string? customDescription)
    {
        Amount = amount;
        CustomDescription = string.IsNullOrWhiteSpace(customDescription) ? null : customDescription.Trim();
    }

    public decimal Amount { get; }
    public string? CustomDescription { get; }
}

/// <summary>
/// Teclado numérico táctil integrado (0-9, ., C, Borrar, +, Aceptar) reutilizable en
/// POS, Cobro, Corte de Caja, Flujo de Efectivo, Monto Libre y Login por PIN.
/// Cuando AllowCalculatorMode=True, añade un modo Calculadora aritmética con acción "Agregar como General".
/// </summary>
public sealed partial class NumPadControl : UserControl
{
    public static readonly DependencyProperty ShowDecimalKeyProperty =
        DependencyProperty.Register(
            nameof(ShowDecimalKey),
            typeof(bool),
            typeof(NumPadControl),
            new PropertyMetadata(true, OnLayoutPropertyChanged));

    public static readonly DependencyProperty ShowPlusKeyProperty =
        DependencyProperty.Register(
            nameof(ShowPlusKey),
            typeof(bool),
            typeof(NumPadControl),
            new PropertyMetadata(true, OnLayoutPropertyChanged));

    public static readonly DependencyProperty AcceptLabelProperty =
        DependencyProperty.Register(
            nameof(AcceptLabel),
            typeof(string),
            typeof(NumPadControl),
            new PropertyMetadata("Aceptar", OnLayoutPropertyChanged));

    public static readonly DependencyProperty AllowCalculatorModeProperty =
        DependencyProperty.Register(
            nameof(AllowCalculatorMode),
            typeof(bool),
            typeof(NumPadControl),
            new PropertyMetadata(false, OnLayoutPropertyChanged));

    private readonly CalculatorEngine _calculator = new();
    private bool _isCalculatorMode;

    public event EventHandler<string>? KeyPressed;
    public event EventHandler? BackspacePressed;
    public event EventHandler? ClearPressed;
    public event EventHandler? PlusPressed;
    public event EventHandler? EnterPressed;
    public event EventHandler<bool>? CalculatorModeChanged;
    public event EventHandler<GeneralChargeRequestedEventArgs>? AddGeneralChargeRequested;

    public NumPadControl()
    {
        InitializeComponent();
        AplicarDisposicion();
        ActualizarDisplayCalculadora();
    }

    public bool ShowDecimalKey
    {
        get => (bool)GetValue(ShowDecimalKeyProperty);
        set => SetValue(ShowDecimalKeyProperty, value);
    }

    public bool ShowPlusKey
    {
        get => (bool)GetValue(ShowPlusKeyProperty);
        set => SetValue(ShowPlusKeyProperty, value);
    }

    public string AcceptLabel
    {
        get => (string)GetValue(AcceptLabelProperty);
        set => SetValue(AcceptLabelProperty, value);
    }

    public bool AllowCalculatorMode
    {
        get => (bool)GetValue(AllowCalculatorModeProperty);
        set => SetValue(AllowCalculatorModeProperty, value);
    }

    public bool IsCalculatorMode => _isCalculatorMode;

    public void SetCalculatorMode(bool enabled)
    {
        if (!AllowCalculatorMode)
            enabled = false;

        if (_isCalculatorMode == enabled)
            return;

        _isCalculatorMode = enabled;
        AplicarModoVisual();
        CalculatorModeChanged?.Invoke(this, _isCalculatorMode);
    }

    private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is NumPadControl control)
            control.AplicarDisposicion();
    }

    private void AplicarDisposicion()
    {
        if (EnterBtn is null)
            return;

        if (!AllowCalculatorMode && _isCalculatorMode)
            _isCalculatorMode = false;

        ModeToggleBar.Visibility = AllowCalculatorMode ? Visibility.Visible : Visibility.Collapsed;
        AplicarModoVisual();

        EnterBtn.Content = string.IsNullOrWhiteSpace(AcceptLabel) ? "Aceptar" : AcceptLabel;
        DecimalBtn.Visibility = ShowDecimalKey ? Visibility.Visible : Visibility.Collapsed;
        PlusBtn.Visibility = ShowPlusKey ? Visibility.Visible : Visibility.Collapsed;

        if (!ShowDecimalKey && !ShowPlusKey)
        {
            Grid.SetColumn(ZeroBtn, 0);
            Grid.SetColumnSpan(ZeroBtn, 3);

            Grid.SetRow(EnterBtn, 2);
            Grid.SetRowSpan(EnterBtn, 2);
            Grid.SetColumn(EnterBtn, 3);
            Grid.SetColumnSpan(EnterBtn, 1);
        }
        else if (!ShowDecimalKey)
        {
            Grid.SetColumn(ZeroBtn, 0);
            Grid.SetColumnSpan(ZeroBtn, 2);

            Grid.SetRow(EnterBtn, 3);
            Grid.SetRowSpan(EnterBtn, 1);
            Grid.SetColumn(EnterBtn, 2);
            Grid.SetColumnSpan(EnterBtn, 2);
        }
        else
        {
            Grid.SetColumn(ZeroBtn, 0);
            Grid.SetColumnSpan(ZeroBtn, 1);

            if (!ShowPlusKey)
            {
                Grid.SetRow(EnterBtn, 2);
                Grid.SetRowSpan(EnterBtn, 2);
                Grid.SetColumn(EnterBtn, 3);
                Grid.SetColumnSpan(EnterBtn, 1);
                Grid.SetColumnSpan(ZeroBtn, 2);
                Grid.SetColumn(DecimalBtn, 2);
            }
            else
            {
                Grid.SetColumn(DecimalBtn, 1);
                Grid.SetRow(EnterBtn, 3);
                Grid.SetRowSpan(EnterBtn, 1);
                Grid.SetColumn(EnterBtn, 2);
                Grid.SetColumnSpan(EnterBtn, 2);
            }
        }
    }

    private void AplicarModoVisual()
    {
        if (PosPadGrid is null || CalculatorPanel is null)
            return;

        PosPadGrid.Visibility = _isCalculatorMode ? Visibility.Collapsed : Visibility.Visible;
        CalculatorPanel.Visibility = _isCalculatorMode ? Visibility.Visible : Visibility.Collapsed;

        var primary = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        PosModeBtn.Style = _isCalculatorMode ? normal : primary;
        CalcModeBtn.Style = _isCalculatorMode ? primary : normal;
    }

    // ---------- MODO POS ----------

    private void OnSelectPosModeClick(object sender, RoutedEventArgs e) => SetCalculatorMode(false);
    private void OnSelectCalcModeClick(object sender, RoutedEventArgs e) => SetCalculatorMode(true);

    private void OnDigitClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Content is string key)
            KeyPressed?.Invoke(this, key);
    }

    private void OnBackspaceClick(object sender, RoutedEventArgs e) =>
        BackspacePressed?.Invoke(this, EventArgs.Empty);

    private void OnClearClick(object sender, RoutedEventArgs e) =>
        ClearPressed?.Invoke(this, EventArgs.Empty);

    private void OnPlusClick(object sender, RoutedEventArgs e) =>
        PlusPressed?.Invoke(this, EventArgs.Empty);

    private void OnEnterClick(object sender, RoutedEventArgs e) =>
        EnterPressed?.Invoke(this, EventArgs.Empty);

    // ---------- MODO CALCULADORA ----------

    private void OnCalcDigitClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Content is string digit)
        {
            _calculator.InputDigit(digit);
            ActualizarDisplayCalculadora();
        }
    }

    private void OnCalcDecimalClick(object sender, RoutedEventArgs e)
    {
        _calculator.InputDecimal();
        ActualizarDisplayCalculadora();
    }

    private void OnCalcOperatorClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Content is string op)
        {
            _calculator.InputOperator(op);
            ActualizarDisplayCalculadora();
        }
    }

    private void OnCalcEqualsClick(object sender, RoutedEventArgs e)
    {
        _calculator.Evaluate();
        ActualizarDisplayCalculadora();
    }

    private void OnCalcBackspaceClick(object sender, RoutedEventArgs e)
    {
        _calculator.Backspace();
        ActualizarDisplayCalculadora();
    }

    private void OnCalcClearClick(object sender, RoutedEventArgs e)
    {
        _calculator.Clear();
        CalcConceptBox.Text = string.Empty;
        ActualizarDisplayCalculadora();
    }

    private void OnAddAsGeneralClick(object sender, RoutedEventArgs e)
    {
        if (!_calculator.TryGetPositiveChargeAmount(out var amount))
            return;

        var concepto = CalcConceptBox.Text;
        AddGeneralChargeRequested?.Invoke(this, new GeneralChargeRequestedEventArgs(amount, concepto));

        _calculator.Clear();
        CalcConceptBox.Text = string.Empty;
        ActualizarDisplayCalculadora();
    }

    private void ActualizarDisplayCalculadora()
    {
        if (CalcDisplayText is null || CalcExpressionText is null || AddGeneralBtn is null)
            return;

        CalcExpressionText.Text = _calculator.ExpressionText;
        CalcDisplayText.Text = _calculator.DisplayText;
        CalcDisplayText.Foreground = _calculator.HasError
            ? (Brush)Application.Current.Resources["DangerBrush"]
            : (Brush)Application.Current.Resources["TextPrimaryBrush"];

        if (_calculator.TryGetPositiveChargeAmount(out var monto))
        {
            AddGeneralBtn.IsEnabled = true;
            AddGeneralBtn.Content = $"+ Agregar como General ({monto:C2})";
        }
        else
        {
            AddGeneralBtn.IsEnabled = false;
            AddGeneralBtn.Content = "+ Agregar como General";
        }
    }
}
