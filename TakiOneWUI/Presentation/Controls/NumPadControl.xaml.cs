using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TakiOneWUI.Presentation.Controls;

/// <summary>
/// Teclado numérico táctil integrado (0-9, ., C, Borrar, +, Aceptar) reutilizable en
/// POS, Cobro, Corte de Caja, Flujo de Efectivo, Monto Libre y Login por PIN.
/// Usa AllowFocusOnInteraction=False para no robar el foco al campo activo.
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

    public event EventHandler<string>? KeyPressed;
    public event EventHandler? BackspacePressed;
    public event EventHandler? ClearPressed;
    public event EventHandler? PlusPressed;
    public event EventHandler? EnterPressed;

    public NumPadControl()
    {
        InitializeComponent();
        AplicarDisposicion();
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

    private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is NumPadControl control)
            control.AplicarDisposicion();
    }

    private void AplicarDisposicion()
    {
        if (EnterBtn is null)
            return;

        EnterBtn.Content = string.IsNullOrWhiteSpace(AcceptLabel) ? "Aceptar" : AcceptLabel;
        DecimalBtn.Visibility = ShowDecimalKey ? Visibility.Visible : Visibility.Collapsed;
        PlusBtn.Visibility = ShowPlusKey ? Visibility.Visible : Visibility.Collapsed;

        if (!ShowDecimalKey && !ShowPlusKey)
        {
            // Disposición compacta tipo PIN: 0 ocupa columnas 0..2 y Entrar ocupa filas 2..3 en columna 3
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
}
