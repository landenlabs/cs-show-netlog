// Copyright (c) 2026 LanDen Labs - Dennis Lang
using System.ComponentModel;

namespace ShowNetLog;

/// <summary>Checkable remote port shown in the RPort drop-down.</summary>
public sealed class PortFilterItem(int port) : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs IsSelectedChanged = new(nameof(IsSelected));

    public event PropertyChangedEventHandler? PropertyChanged;

    public int Port { get; } = port;

    public bool IsSelected
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            PropertyChanged?.Invoke(this, IsSelectedChanged);
        }
    } = true;
}
