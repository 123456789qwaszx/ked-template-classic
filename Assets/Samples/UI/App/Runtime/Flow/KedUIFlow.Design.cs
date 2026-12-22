using Ked.ProjectUI;
using Newtonsoft.Json.Linq;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private ProjectDialogueView _projectDialogue;
        internal void WatchDialogue(string project, bool live)
        {
            _projectDialogue ??= new ProjectDialogueView(() => _playScreen.Dialogue,
                () => IsPlayRoot && !_ui.HasPanel && _dialog == null && !_playScreen.IsHudHidden && !_launcher.IsTransitioning);
            _projectDialogue.WatchDialogue(project, live);
        }

        private void PollDialogue() => _projectDialogue?.PollDialogue();
        private void ReleaseDialogue() => _projectDialogue?.Dispose();
        internal void DialogueRendered(object context, TMPro.TMP_Text line) => _projectDialogue?.DialogueRendered(context, line);
        internal JObject DialogueReport(object context) => _projectDialogue?.DialogueReport(context);
    }
}
