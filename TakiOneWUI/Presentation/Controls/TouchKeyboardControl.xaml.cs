using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TakiOneWUI.Presentation.Controls;

/// <summary>
/// Teclado QWERTY táctil en español (incluye Ñ y vocales acentuadas) integrado nativamente en la app,
/// sin depender del teclado flotante del sistema operativo. Acoplado en la fila inferior de MainWindow.
/// </summary>
public sealed partial class TouchKeyboardControl : UserControl
{
    private static readonly string[] Numeros = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };
    private static readonly string[] AcentosLower = new[] { "á", "é", "í", "ó", "ú", "ü", "@", "#", "$", "/" };
    private static readonly string[] AcentosUpper = new[] { "Á", "É", "Í", "Ó", "Ú", "Ü", "@", "#", "$", "/" };

    private Control? _targetControl;
    private bool _shiftActive = true;
    private bool _accentsMode;

    public event EventHandler? KeyboardHidden;
    public event EventHandler? EnterPressed;

    public TouchKeyboardControl()
    {
        InitializeComponent();
        ActualizarEtiquetasTeclas();
    }

    public Control? TargetControl => _targetControl;

    public void ShowFor(Control target)
    {
        _targetControl = target;
        Visibility = Visibility.Visible;
        ActualizarEtiquetasTeclas();
        target.StartBringIntoView();
    }

    public void Hide()
    {
        Visibility = Visibility.Collapsed;
        KeyboardHidden?.Invoke(this, EventArgs.Empty);
    }

    private void OnCharKeyClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Content is not string text || string.IsNullOrEmpty(text))
            return;

        InsertarTexto(text);

        // Tras la primera mayúscula, pasar automáticamente a minúsculas (ergonomía táctil estándar)
        if (_shiftActive && btn.Tag is string tag && tag == "letter")
        {
            _shiftActive = false;
            ActualizarEtiquetasTeclas();
        }
    }

    private void OnSpaceClick(object sender, RoutedEventArgs e) =>
        InsertarTexto(" ");

    private void OnBackspaceClick(object sender, RoutedEventArgs e)
    {
        if (_targetControl is TextBox tb)
        {
            if (tb.IsReadOnly)
                return;

            var text = tb.Text ?? string.Empty;
            var start = tb.SelectionStart;
            var len = tb.SelectionLength;

            if (len > 0 && start >= 0 && start + len <= text.Length)
            {
                tb.Text = text.Remove(start, len);
                tb.SelectionStart = start;
            }
            else if (start > 0 && start <= text.Length)
            {
                tb.Text = text.Remove(start - 1, 1);
                tb.SelectionStart = start - 1;
            }
            else if (text.Length > 0)
            {
                tb.Text = text[..^1];
                tb.SelectionStart = tb.Text.Length;
            }
        }
        else if (_targetControl is PasswordBox pb)
        {
            if (pb.Password.Length > 0)
                pb.Password = pb.Password[..^1];
        }
    }

    private void OnShiftClick(object sender, RoutedEventArgs e)
    {
        _shiftActive = !_shiftActive;
        ActualizarEtiquetasTeclas();
    }

    private void OnAccentsToggleClick(object sender, RoutedEventArgs e)
    {
        _accentsMode = !_accentsMode;
        ActualizarEtiquetasTeclas();
    }

    private void OnEnterClick(object sender, RoutedEventArgs e)
    {
        if (_targetControl is TextBox tb && tb.AcceptsReturn)
        {
            InsertarTexto(Environment.NewLine);
            return;
        }

        EnterPressed?.Invoke(this, EventArgs.Empty);
        Hide();
    }

    private void OnHideClick(object sender, RoutedEventArgs e) => Hide();

    private void InsertarTexto(string texto)
    {
        if (_targetControl is TextBox tb)
        {
            if (tb.IsReadOnly)
                return;

            var actual = tb.Text ?? string.Empty;
            var start = Math.Clamp(tb.SelectionStart, 0, actual.Length);
            var len = Math.Clamp(tb.SelectionLength, 0, actual.Length - start);

            var nuevo = actual.Remove(start, len).Insert(start, texto);
            if (tb.MaxLength > 0 && nuevo.Length > tb.MaxLength)
                return;

            tb.Text = nuevo;
            tb.SelectionStart = start + texto.Length;
            tb.SelectionLength = 0;
        }
        else if (_targetControl is PasswordBox pb)
        {
            var nuevo = pb.Password + texto;
            if (pb.MaxLength > 0 && nuevo.Length > pb.MaxLength)
                return;

            pb.Password = nuevo;
        }
    }

    private void ActualizarEtiquetasTeclas()
    {
        var topButtons = new[]
        {
            TopKey0, TopKey1, TopKey2, TopKey3, TopKey4,
            TopKey5, TopKey6, TopKey7, TopKey8, TopKey9
        };

        var topSource = _accentsMode
            ? (_shiftActive ? AcentosUpper : AcentosLower)
            : Numeros;

        for (var i = 0; i < topButtons.Length; i++)
        {
            if (topButtons[i] is not null)
                topButtons[i].Content = topSource[i];
        }

        ActualizarLetrasEnGrid(Row1Grid);
        ActualizarLetrasEnGrid(Row2Grid);
        ActualizarLetrasEnGrid(Row3Grid);

        if (ShiftBtn is not null)
            ShiftBtn.Content = _shiftActive ? "⇧ MAYÚS" : "⇧ minús";

        if (AccentsBtn is not null)
            AccentsBtn.Content = _accentsMode ? "123" : "áéí / @";
    }

    private void ActualizarLetrasEnGrid(Grid? grid)
    {
        if (grid is null)
            return;

        foreach (var child in grid.Children)
        {
            if (child is Button btn && btn.Tag is string tag && tag == "letter" && btn.Content is string ch)
            {
                btn.Content = _shiftActive ? ch.ToUpperInvariant() : ch.ToLowerInvariant();
            }
        }
    }
}
