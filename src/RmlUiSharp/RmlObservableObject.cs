using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace RmlUiSharp;

/// <summary>Provides change notifications for properties bound to an RmlUi data model.</summary>
public abstract class RmlObservableObject : INotifyPropertyChanged
{
    /// <summary>Raised after a property value changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Changes a field and raises a notification when the value differs.</summary>
    /// <typeparam name="T">The field's value type.</typeparam>
    /// <param name="field">The field to update.</param>
    /// <param name="value">The new value.</param>
    /// <param name="propertyName">The property name, inferred from the caller by default.</param>
    /// <returns>True when the value changed.</returns>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    /// <summary>Raises a property change notification.</summary>
    /// <param name="propertyName">The property name, inferred from the caller by default. Null or empty indicates all properties.</param>
    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
