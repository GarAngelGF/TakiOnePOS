using System.Globalization;

namespace TakiOneWUI.Presentation.Controls;

/// <summary>
/// Motor aritmético determinista para el Modo Calculadora del NumPad del POS.
/// Soporta +, -, ×, ÷, decimales, precedencia de operadores, encadenamiento y manejo seguro de división entre cero.
/// </summary>
public sealed class CalculatorEngine
{
    private readonly List<string> _tokens = new();
    private string _currentEntry = "0";
    private bool _hasDecimal;
    private bool _justEvaluated;
    private string _expressionDisplay = string.Empty;
    private string? _errorMessage;

    public string ExpressionText => _expressionDisplay;

    public string DisplayText => _errorMessage ?? _currentEntry;

    public bool HasError => _errorMessage is not null;

    public string? ErrorMessage => _errorMessage;

    public void Clear()
    {
        _tokens.Clear();
        _currentEntry = "0";
        _hasDecimal = false;
        _justEvaluated = false;
        _expressionDisplay = string.Empty;
        _errorMessage = null;
    }

    public void InputDigit(string digit)
    {
        if (string.IsNullOrEmpty(digit))
            return;

        var isDoubleZero = digit == "00";
        if (!isDoubleZero && (digit.Length != 1 || !char.IsDigit(digit[0])))
            return;

        if (_errorMessage is not null || _justEvaluated)
            Clear();

        if (_currentEntry == "0")
        {
            _currentEntry = isDoubleZero ? "0" : digit;
        }
        else if (_currentEntry.Length + digit.Length <= 14)
        {
            _currentEntry += digit;
        }
        else if (isDoubleZero && _currentEntry.Length < 14)
        {
            _currentEntry += "0";
        }

        ActualizarExpresionEnCurso();
    }

    public void InputDecimal()
    {
        if (_errorMessage is not null || _justEvaluated)
            Clear();

        if (_hasDecimal)
            return;

        _hasDecimal = true;
        _currentEntry = string.IsNullOrEmpty(_currentEntry) ? "0." : _currentEntry + ".";
        ActualizarExpresionEnCurso();
    }

    public void Backspace()
    {
        if (_errorMessage is not null)
        {
            Clear();
            return;
        }

        if (_justEvaluated)
        {
            _justEvaluated = false;
            _expressionDisplay = string.Empty;
        }

        if (_currentEntry.Length <= 1)
        {
            _currentEntry = "0";
            _hasDecimal = false;
        }
        else
        {
            var removed = _currentEntry[^1];
            _currentEntry = _currentEntry[..^1];
            if (removed == '.')
                _hasDecimal = false;
            if (_currentEntry is "" or "-")
            {
                _currentEntry = "0";
                _hasDecimal = false;
            }
        }

        ActualizarExpresionEnCurso();
    }

    public void InputOperator(string op)
    {
        var normalized = op switch
        {
            "+" => "+",
            "-" => "-",
            "*" or "×" or "x" or "X" => "×",
            "/" or "÷" => "÷",
            _ => null
        };

        if (normalized is null)
            return;

        if (_errorMessage is not null)
            Clear();

        if (_justEvaluated)
        {
            _tokens.Clear();
            _tokens.Add(NormalizarNumero(_currentEntry));
            _tokens.Add(normalized);
            _currentEntry = "0";
            _hasDecimal = false;
            _justEvaluated = false;
            _expressionDisplay = string.Join(" ", _tokens);
            return;
        }

        // Si el usuario pulsa otro operador sin haber escrito el siguiente operando, reemplazar el último operador
        if (_tokens.Count > 0 && EsOperador(_tokens[^1]) && _currentEntry == "0" && !_hasDecimal)
        {
            _tokens[^1] = normalized;
            _expressionDisplay = string.Join(" ", _tokens);
            return;
        }

        _tokens.Add(NormalizarNumero(_currentEntry));
        _tokens.Add(normalized);
        _currentEntry = "0";
        _hasDecimal = false;
        _expressionDisplay = string.Join(" ", _tokens);
    }

    public bool Evaluate()
    {
        if (_errorMessage is not null)
            return false;

        var evalTokens = new List<string>(_tokens);
        if (evalTokens.Count == 0 || EsOperador(evalTokens[^1]))
            evalTokens.Add(NormalizarNumero(_currentEntry));

        if (!EvaluarTokens(evalTokens, out var resultado, out var error))
        {
            _errorMessage = error;
            _expressionDisplay = string.Join(" ", evalTokens) + " =";
            _tokens.Clear();
            _justEvaluated = true;
            return false;
        }

        var redondeado = Math.Round(resultado, 4, MidpointRounding.AwayFromZero);
        _expressionDisplay = string.Join(" ", evalTokens) + " =";
        _currentEntry = FormatearResultado(redondeado);
        _hasDecimal = _currentEntry.Contains('.');
        _tokens.Clear();
        _justEvaluated = true;
        _errorMessage = null;
        return true;
    }

    /// <summary>
    /// Obtiene un importe monetario positivo (> 0, redondeado a 2 decimales) listo para agregarse como cargo "General".
    /// Si hay una operación pendiente sin pulsar '=', evalúa de forma segura antes de devolver el monto.
    /// </summary>
    public bool TryGetPositiveChargeAmount(out decimal amount)
    {
        amount = 0m;
        if (_errorMessage is not null)
            return false;

        if (_tokens.Count > 0)
        {
            var preview = new List<string>(_tokens);
            if (EsOperador(preview[^1]))
                preview.Add(NormalizarNumero(_currentEntry));

            if (!EvaluarTokens(preview, out var res, out _))
                return false;

            var rounded = Math.Round(res, 2, MidpointRounding.AwayFromZero);
            if (rounded <= 0m)
                return false;

            amount = rounded;
            return true;
        }

        if (!decimal.TryParse(_currentEntry, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
            return false;

        var valor = Math.Round(parsed, 2, MidpointRounding.AwayFromZero);
        if (valor <= 0m)
            return false;

        amount = valor;
        return true;
    }

    private void ActualizarExpresionEnCurso()
    {
        if (_tokens.Count == 0)
            _expressionDisplay = string.Empty;
        else
            _expressionDisplay = string.Join(" ", _tokens) + " " + _currentEntry;
    }

    private static bool EsOperador(string token) => token is "+" or "-" or "×" or "÷";

    private static string NormalizarNumero(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == ".")
            return "0";
        if (raw.EndsWith('.'))
            return raw[..^1];
        return raw;
    }

    private static string FormatearResultado(decimal value)
    {
        var text = value.ToString("0.####", CultureInfo.InvariantCulture);
        return text == "-0" ? "0" : text;
    }

    private static bool EvaluarTokens(List<string> tokens, out decimal result, out string? error)
    {
        result = 0m;
        error = null;

        if (tokens.Count == 0)
            return true;

        var values = new List<decimal>();
        var ops = new List<string>();

        for (var i = 0; i < tokens.Count; i++)
        {
            if (i % 2 == 0)
            {
                if (!decimal.TryParse(tokens[i], NumberStyles.Number, CultureInfo.InvariantCulture, out var num))
                {
                    error = "Expresión inválida";
                    return false;
                }
                values.Add(num);
            }
            else
            {
                ops.Add(tokens[i]);
            }
        }

        if (values.Count != ops.Count + 1)
        {
            error = "Expresión incompleta";
            return false;
        }

        try
        {
            // Paso 1: Multiplicación y división (precedencia estándar)
            var reducedVals = new List<decimal> { values[0] };
            var reducedOps = new List<string>();

            for (var i = 0; i < ops.Count; i++)
            {
                var op = ops[i];
                var next = values[i + 1];
                if (op == "×")
                {
                    reducedVals[^1] *= next;
                }
                else if (op == "÷")
                {
                    if (next == 0m)
                    {
                        error = "No se puede dividir entre 0";
                        return false;
                    }
                    reducedVals[^1] /= next;
                }
                else
                {
                    reducedOps.Add(op);
                    reducedVals.Add(next);
                }
            }

            // Paso 2: Suma y resta
            var acc = reducedVals[0];
            for (var i = 0; i < reducedOps.Count; i++)
            {
                acc = reducedOps[i] == "+" ? acc + reducedVals[i + 1] : acc - reducedVals[i + 1];
            }

            result = acc;
            return true;
        }
        catch (OverflowException)
        {
            error = "Número fuera de rango";
            return false;
        }
    }
}
