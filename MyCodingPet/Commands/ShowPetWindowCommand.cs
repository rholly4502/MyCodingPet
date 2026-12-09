using System;
using System.ComponentModel.Design;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using MyCodingPet.Services;
using MyCodingPet.ToolWindows;
using Task = System.Threading.Tasks.Task;

namespace MyCodingPet.Commands
{
    internal sealed class ShowPetWindowCommand
    {
        public const int CommandId = 0x0100;
        public const int ToggleEnabledCommandId = 0x0101;
        public static readonly Guid CommandSet = new Guid("A1B2C3D4-5E6F-4789-90AB-CDEF12345678");

        private readonly AsyncPackage _package;

        private ShowPetWindowCommand(AsyncPackage package, OleMenuCommandService commandService)
        {
            _package = package ?? throw new ArgumentNullException(nameof(package));
            commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));

            var menuCommandID = new CommandID(CommandSet, CommandId);
            var menuItem = new MenuCommand(Execute, menuCommandID);
            commandService.AddCommand(menuItem);

            var toggleId = new CommandID(CommandSet, ToggleEnabledCommandId);
            var toggleItem = new OleMenuCommand(ExecuteToggleEnabled, toggleId);
            toggleItem.BeforeQueryStatus += (sender, _) =>
            {
                if (sender is OleMenuCommand cmd)
                {
                    PetStore.Initialize();
                    cmd.Checked = PetStore.State.Enabled;
                }
            };
            commandService.AddCommand(toggleItem);
        }

        public static ShowPetWindowCommand? Instance { get; private set; }

        public static async Task InitializeAsync(AsyncPackage package)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(package.DisposalToken);

            var commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            if (commandService != null)
            {
                Instance = new ShowPetWindowCommand(package, commandService);
            }
        }

        private void ExecuteToggleEnabled(object sender, EventArgs e)
        {
            PetStore.ToggleEnabled();
        }

        private void Execute(object sender, EventArgs e)
        {
            _ = _package.JoinableTaskFactory.RunAsync(async () =>
            {
                var window = await _package.ShowToolWindowAsync(
                    typeof(PetToolWindow),
                    0,
                    true,
                    _package.DisposalToken);

                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(_package.DisposalToken);
                if (window?.Frame is IVsWindowFrame windowFrame)
                {
                    Microsoft.VisualStudio.ErrorHandler.ThrowOnFailure(windowFrame.Show());
                }
            });
        }
    }
}
