using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TakiOneWUI.Presentation.ViewModels;

public abstract class ViewModelBase : INotifyPropertyChanged
{
    private bool _isBusy;
    private string _statusMessage = string.Empty;
    private bool _isError;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsBusy
    {
        get => _isBusy;
        protected set => SetProperty(ref _isBusy, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        protected set => SetProperty(ref _statusMessage, value);
    }

    public bool IsError
    {
        get => _isError;
        protected set => SetProperty(ref _isError, value);
    }

    protected void SetStatus(string message, bool isError = false)
    {
        IsError = isError;
        StatusMessage = message;
    }

    protected void ClearStatus()
    {
        IsError = false;
        StatusMessage = string.Empty;
    }

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
