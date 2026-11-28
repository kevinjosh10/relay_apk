using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;

namespace Relay.Desktop.Notch;

/// <summary>
/// The notch shape. A plain Border is invisible to UI Automation, so screen readers (NVDA, Narrator)
/// could not find or activate the island. This exposes it as a named button with an Invoke action
/// that does the same as clicking it.
/// </summary>
public sealed class Island : Border
{
    public event EventHandler? Invoked;

    internal void Invoke() => Invoked?.Invoke(this, EventArgs.Empty);

    protected override AutomationPeer OnCreateAutomationPeer() => new IslandPeer(this);

    private sealed class IslandPeer(Island owner) : FrameworkElementAutomationPeer(owner), IInvokeProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;

        protected override string GetClassNameCore() => "RelayIsland";

        protected override bool IsContentElementCore() => true;

        protected override bool IsControlElementCore() => true;

        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.Invoke ? this : base.GetPattern(patternInterface);

        public void Invoke() => owner.Invoke();
    }
}
