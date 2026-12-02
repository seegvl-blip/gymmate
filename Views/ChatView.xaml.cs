using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GymMate.ViewModels;

namespace GymMate.Views;

public partial class ChatView : UserControl
{
    private ChatViewModel? _viewModel;
    private bool _subscribed;

    public ChatView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Subscribe();
        ScrollToEnd();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => Unsubscribe();

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Unsubscribe();
        _viewModel = DataContext as ChatViewModel;
        Subscribe();
        ScrollToEnd();
    }

    private void Subscribe()
    {
        if (_subscribed || _viewModel is null) return;
        _viewModel.Messages.CollectionChanged += OnMessagesChanged;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed || _viewModel is null) return;
        _viewModel.Messages.CollectionChanged -= OnMessagesChanged;
        _subscribed = false;
    }

    private void OnMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
            ScrollToEnd();
    }

    private void ScrollToEnd()
    {
        Dispatcher.BeginInvoke(new Action(() => MessagesScroll.ScrollToEnd()),
            DispatcherPriority.Background);
    }

    private void MessageInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || (Keyboard.Modifiers & ModifierKeys.Shift) != 0) return;
        if (DataContext is not ChatViewModel vm) return;

        if (vm.SendCommand.CanExecute(null))
            vm.SendCommand.Execute(null);
        e.Handled = true;
    }
}
