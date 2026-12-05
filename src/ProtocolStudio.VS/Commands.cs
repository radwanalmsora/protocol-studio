using System;
using System.ComponentModel.Design;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Task = System.Threading.Tasks.Task;

namespace ProtocolStudio.VS
{
    /// <summary>Registers the Tools &gt; Protocol Studio menu commands.</summary>
    internal static class Commands
    {
        public static async Task InitializeAsync(AsyncPackage package)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(package.DisposalToken);

            OleMenuCommandService commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            if (commandService == null) return;

            commandService.AddCommand(new MenuCommand(
                (s, e) => OpenWindow(package),
                new CommandID(PackageGuids.CommandSet, PackageIds.OpenToolWindowCommandId)));

            commandService.AddCommand(new MenuCommand(
                (s, e) => GenerateFromActiveDocument(package),
                new CommandID(PackageGuids.CommandSet, PackageIds.GenerateActiveDocumentCommandId)));
        }

        private static ProtocolStudioToolWindow OpenWindow(AsyncPackage package)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            ToolWindowPane window = package.FindToolWindow(typeof(ProtocolStudioToolWindow), 0, true);
            if (window == null || window.Frame == null)
            {
                throw new NotSupportedException("Cannot create the Protocol Studio tool window.");
            }

            IVsWindowFrame frame = (IVsWindowFrame)window.Frame;
            ErrorHandler.ThrowOnFailure(frame.Show());
            return (ProtocolStudioToolWindow)window;
        }

        private static void GenerateFromActiveDocument(AsyncPackage package)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            ProtocolStudioToolWindow window = OpenWindow(package);
            window.Control.LoadFromActiveDocument();
            window.Control.GenerateAndWrite();
        }
    }
}
