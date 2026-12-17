using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using AlTamam.NativePresentation;

namespace AlTamam.NativeDesktop.Views;

/// <summary>
/// Presentation only. The read-only SQLCipher register is authorized in the
/// native application adapter, never by a UI button or a fabricated role.
/// </summary>
public partial class NativeAutoPreparedRegisterView : UserControl
{
    private const int StandardColumns = 9;
    private NativeAutoPreparedRegisterViewModel? _model;

    public NativeAutoPreparedRegisterView()
    {
        InitializeComponent();
        DataContextChanged += OnContextChanged;
        Loaded += (_, _) => Bind(DataContext as NativeAutoPreparedRegisterViewModel);
        Unloaded += (_, _) => Bind(null);
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
                Dispatcher.BeginInvoke(new Action(() => {
                    if (IsVisible) CloseButton.Focus();
                }), DispatcherPriority.Input);
        };
        PreviewKeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape && _model is { IsOpen: true } model)
            {
                // PreviewKeyDown tunnels through this parent before the
                // attendance review sees it. Cancel only the active review;
                // never force-close a confirmed or uncertain operation.
                args.Handled = true;
                if (model.Review.IsOpen)
                    model.Review.Cancel();
                else
                    model.RequestClose();
            }
        };
    }

    private void OnContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        => Bind(e.NewValue as NativeAutoPreparedRegisterViewModel);

    private void Bind(NativeAutoPreparedRegisterViewModel? model)
    {
        if (ReferenceEquals(_model, model)) return;
        if (_model is not null) _model.PropertyChanged -= OnChanged;
        _model = model;
        if (_model is not null) _model.PropertyChanged += OnChanged;
        RebuildColumns();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(NativeAutoPreparedRegisterViewModel.CustomColumns)
            or nameof(NativeAutoPreparedRegisterViewModel.IsOpen))
            RebuildColumns();
    }

    private void OnRegisterCheckboxChanged(object sender, RoutedEventArgs e)
    {
        if (_model is null || sender is not CheckBox check ||
            check.DataContext is not NativeAutoRegisterRow person)
            return;
        // The VM enforces server-bound selection, maximum 100 and forbids
        // mutating an in-flight confirmed operation. UI only reflects choice.
        _model.SetRowSelected(person, check.IsChecked == true);
    }

    private void RebuildColumns()
    {
        while (RegisterGrid.Columns.Count > StandardColumns)
            RegisterGrid.Columns.RemoveAt(RegisterGrid.Columns.Count - 1);
        if (_model is not { IsOpen: true }) return;
        var columns = _model.CustomColumns;
        for (int i = 0; i < columns.Count; i++)
            RegisterGrid.Columns.Add(new DataGridTextColumn
            {
                Header = columns[i].Caption,
                Binding = new Binding($"CustomCells[{i}]"),
                Width = new DataGridLength(135, DataGridLengthUnitType.Pixel),
                IsReadOnly = true
            });
    }
}
