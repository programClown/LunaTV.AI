using System;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using LunaTV.AI.ViewModels;
using TKCode.Arc;
using Slider = Avalonia.Controls.Slider;

namespace LunaTV.AI.Views;

public partial class MpvPlayerWindow : Window
{
    public MpvPlayerWindow()
    {
        InitializeComponent();
        DataContext = new MpvPlayerWindowModel();
        Dispatcher.UIThread.InvokeAsync(  () =>  ((MpvPlayerWindowModel)DataContext).Play());
    }
}
