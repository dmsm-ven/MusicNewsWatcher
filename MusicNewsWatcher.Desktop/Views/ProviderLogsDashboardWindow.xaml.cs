using System;
using System.ComponentModel;
using System.Windows;

namespace MusicNewsWatcher.Desktop.Views;

public partial class ProviderLogsDashboardWindow : Window
{
    public ProviderLogsDashboardWindow()
    {
        InitializeComponent();
        Closed += OnClosed;
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is IDisposable disposable)
            disposable.Dispose();
    }
}
