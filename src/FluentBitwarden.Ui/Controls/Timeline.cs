namespace FluentBitwarden.Ui.Controls;

[DependencyProperty<object>("Header")]
[DependencyProperty<DataTemplate>("HeaderTemplate")]
[DependencyProperty<string>("ToggleAutomationName")]
public sealed partial class Timeline : ItemsControl
{
    public Timeline() => DefaultStyleKey = typeof(Timeline);

    protected override bool IsItemItsOwnContainerOverride(object item) => false;

    protected override DependencyObject GetContainerForItemOverride() => new ContentControl();

}
