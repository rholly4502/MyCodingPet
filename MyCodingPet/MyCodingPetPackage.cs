using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using MyCodingPet.Commands;
using MyCodingPet.Services;
using MyCodingPet.ToolWindows;
using Task = System.Threading.Tasks.Task;

namespace MyCodingPet
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [Guid(PackageGuidString)]
    [ProvideMenuResource("Menus.ctmenu", 3)]
    [ProvideToolWindow(typeof(PetToolWindow), Style = VsDockStyle.Tabbed, Window = ToolWindowGuids80.SolutionExplorer)]
    [ProvideAutoLoad(UIContextGuids80.NoSolution, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideAutoLoad(UIContextGuids80.SolutionExists, PackageAutoLoadFlags.BackgroundLoad)]
    public sealed class MyCodingPetPackage : AsyncPackage
    {
        public const string PackageGuidString = "7E4A1C2B-8D3F-4E91-A6C0-5B2F1D8E3A90";

        // Keep strong references so DTE COM event sinks are not garbage-collected.
        private Events? _dteEvents;
        private DocumentEvents? _documentEvents;
        private BuildEvents? _buildEvents;
        private DebuggerEvents? _debuggerEvents;
        private bool _currentBuildSucceeded = true;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            PetStore.Initialize();
            await ShowPetWindowCommand.InitializeAsync(this);
            HookIdeEvents();
        }

        private void HookIdeEvents()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                if (GetService(typeof(DTE)) is DTE2 dte)
                {
                    _dteEvents = dte.Events;
                    _documentEvents = _dteEvents.DocumentEvents;
                    _buildEvents = _dteEvents.BuildEvents;
                    _debuggerEvents = _dteEvents.DebuggerEvents;

                    _documentEvents.DocumentSaved += OnDocumentSaved;
                    _buildEvents.OnBuildBegin += OnBuildBegin;
                    _buildEvents.OnBuildProjConfigDone += OnBuildProjConfigDone;
                    _buildEvents.OnBuildDone += OnBuildDone;
                    _debuggerEvents.OnEnterBreakMode += OnEnterBreakMode;
                    _debuggerEvents.OnEnterRunMode += OnEnterRunMode;
                }
            }
            catch
            {
                // Non-fatal: the pet still works interactively even if DTE events fail to attach.
            }
        }

        private void OnDocumentSaved(Document document)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (!PetStore.State.Enabled) return;
            var name = document != null ? Path.GetFileName(document.Name) : "file";
            var up = PetStore.ApplyActivity(IdeActivityKind.DocumentSaved);
            PetEventHub.Publish(IdeActivityKind.DocumentSaved, name ?? "file", up);
        }

        private void OnBuildBegin(vsBuildScope scope, vsBuildAction action)
        {
            if (!PetStore.State.Enabled) return;
            _currentBuildSucceeded = true;
            PetEventHub.Publish(IdeActivityKind.BuildStarted);
        }

        private void OnBuildProjConfigDone(string project, string projectConfig, string platform, string solutionConfig, bool success)
        {
            if (!PetStore.State.Enabled) return;
            if (!success)
            {
                _currentBuildSucceeded = false;
            }
        }

        private void OnBuildDone(vsBuildScope scope, vsBuildAction action)
        {
            if (!PetStore.State.Enabled) return;
            var kind = _currentBuildSucceeded
                ? IdeActivityKind.BuildSucceeded
                : IdeActivityKind.BuildFailed;
            var up = PetStore.ApplyActivity(kind);
            PetEventHub.Publish(kind, string.Empty, up);
        }

        private void OnEnterBreakMode(dbgEventReason reason, ref dbgExecutionAction executionAction)
        {
            if (!PetStore.State.Enabled) return;
            PetEventHub.Publish(IdeActivityKind.DebugBreakEntered);
        }

        private void OnEnterRunMode(dbgEventReason reason)
        {
            if (!PetStore.State.Enabled) return;
            PetEventHub.Publish(IdeActivityKind.DebugRunEntered);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ThreadHelper.JoinableTaskFactory.Run(async () =>
                {
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    PetStore.SaveNow();
                    if (_documentEvents != null)
                    {
                        _documentEvents.DocumentSaved -= OnDocumentSaved;
                    }
                    if (_buildEvents != null)
                    {
                        _buildEvents.OnBuildBegin -= OnBuildBegin;
                        _buildEvents.OnBuildProjConfigDone -= OnBuildProjConfigDone;
                        _buildEvents.OnBuildDone -= OnBuildDone;
                    }
                    if (_debuggerEvents != null)
                    {
                        _debuggerEvents.OnEnterBreakMode -= OnEnterBreakMode;
                        _debuggerEvents.OnEnterRunMode -= OnEnterRunMode;
                    }
                });
            }

            base.Dispose(disposing);
        }
    }
}
