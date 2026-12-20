using System.ComponentModel;
using System.Text.Json.Serialization;

namespace UtilitySuite.Services;

// One line in a list that the user can tick. Never ticked to begin with: choosing is always up to them.
public class Choice : INotifyPropertyChanged
{
    private bool _isSelected;

    // Set when it's offered to another PC, which uses it to say which item it means.
    public string Key { get; set; } = string.Empty;

    public required string Name { get; init; }
    public required string Description { get; init; }

    // Shown on the right, for example a size.
    public string Detail { get; init; } = string.Empty;

    // Something the user should know before ticking it.
    public string? Warning { get; init; }

    [JsonIgnore]
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
