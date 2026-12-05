namespace FluentBitwarden.Ui.Controls;

[TemplateVisualState(Name = StateNoHeading, GroupName = GroupHeadingStates)]
[TemplateVisualState(Name = StateHasHeading, GroupName = GroupHeadingStates)]
[DependencyProperty<string>("Heading")]
public partial class CardGroup : ItemsControl
{
    private const string GroupHeadingStates = "HeadingStates";
    private const string StateNoHeading = "NoHeading";
    private const string StateHasHeading = "HasHeading";

    public CardGroup()
    {
        DefaultStyleKey = typeof(CardGroup);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        UpdateHeadingState();
    }

    partial void OnHeadingChanged() => UpdateHeadingState();

    private void UpdateHeadingState() =>
        VisualStateManager.GoToState(this, string.IsNullOrWhiteSpace(Heading) ? StateNoHeading : StateHasHeading, false);
}
