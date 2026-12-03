using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using GymMate.ViewModels;

namespace GymMate.Views;

public partial class AdminView : UserControl
{
    public AdminView() => InitializeComponent();

    private void TableGrid_AutoGeneratingColumn(object sender,
        DataGridAutoGeneratingColumnEventArgs e)
    {
        var isReadOnly = DataContext is AdminViewModel viewModel &&
                         viewModel.Table is not null &&
                         viewModel.Table.Columns.Contains(e.PropertyName) &&
                         viewModel.Table.Columns[e.PropertyName]!.ReadOnly;

        if (isReadOnly)
            e.Column.IsReadOnly = true;

        if (e.Column is DataGridTextColumn textColumn)
        {
            textColumn.ElementStyle = (Style)FindResource("AdminGridText");
            textColumn.EditingElementStyle = (Style)FindResource("AdminGridEditingText");

            if (textColumn.Binding is Binding binding)
                binding.Mode = isReadOnly ? BindingMode.OneWay : BindingMode.TwoWay;
        }

        e.Column.Width = DataGridLength.Auto;
    }
}
