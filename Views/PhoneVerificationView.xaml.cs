using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GymMate.ViewModels;

namespace GymMate.Views;

public partial class PhoneVerificationView : UserControl
{
    private bool _syncing;

    public PhoneVerificationView()
    {
        InitializeComponent();
        DataObject.AddPastingHandler(CodeBox1, CodeBox_Pasting);
        DataObject.AddPastingHandler(CodeBox2, CodeBox_Pasting);
        DataObject.AddPastingHandler(CodeBox3, CodeBox_Pasting);
        DataObject.AddPastingHandler(CodeBox4, CodeBox_Pasting);
    }

    private void CodeBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncing || sender is not TextBox box)
            return;

        if (box.Text.Length > 0)
        {
            var next = box == CodeBox1 ? CodeBox2
                : box == CodeBox2 ? CodeBox3
                : box == CodeBox3 ? CodeBox4
                : null;
            next?.Focus();
        }

        SyncCode();
    }

    private void CodeBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Back || sender is not TextBox box || box.Text.Length > 0)
            return;

        var previous = box == CodeBox2 ? CodeBox1
            : box == CodeBox3 ? CodeBox2
            : box == CodeBox4 ? CodeBox3
            : null;
        previous?.Focus();
    }

    private void CodeBox_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.DataObject.GetDataPresent(typeof(string)))
            return;

        var text = (string?)e.DataObject.GetData(typeof(string)) ?? "";
        var digits = new string(text.Where(char.IsDigit).Take(4).ToArray());
        if (digits.Length == 0)
            return;

        e.CancelCommand();
        FillBoxes(digits);
        SyncCode();
    }

    private void CodePanel_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is not true)
            return;

        FillBoxes("");
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => CodeBox1.Focus()));
    }

    private void FillBoxes(string digits)
    {
        _syncing = true;
        var boxes = new[] { CodeBox1, CodeBox2, CodeBox3, CodeBox4 };
        for (var i = 0; i < boxes.Length; i++)
            boxes[i].Text = i < digits.Length ? digits[i].ToString() : "";
        _syncing = false;

        var focusIndex = Math.Min(digits.Length, boxes.Length - 1);
        boxes[focusIndex].Focus();
    }

    private void SyncCode()
    {
        if (DataContext is PhoneVerificationViewModel vm)
            vm.Code = CodeBox1.Text + CodeBox2.Text + CodeBox3.Text + CodeBox4.Text;
    }
}
