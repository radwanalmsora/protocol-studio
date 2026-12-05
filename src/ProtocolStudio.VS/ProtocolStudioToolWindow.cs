using System.Runtime.InteropServices;
using Microsoft.VisualStudio.Shell;

namespace ProtocolStudio.VS
{
    /// <summary>Hosts the Protocol Studio WPF control inside Visual Studio.</summary>
    [Guid(PackageGuids.ToolWindowGuidString)]
    public sealed class ProtocolStudioToolWindow : ToolWindowPane
    {
        public ProtocolStudioToolWindow() : base(null)
        {
            Caption = "Protocol Studio";
            Content = new ProtocolStudioControl();
        }

        public ProtocolStudioControl Control
        {
            get { return (ProtocolStudioControl)Content; }
        }
    }
}
