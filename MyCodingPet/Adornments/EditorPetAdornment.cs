using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;

namespace MyCodingPet.Adornments
{
    [Export(typeof(IWpfTextViewCreationListener))]
    [ContentType("text")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    internal sealed class EditorPetTextViewCreationListener : IWpfTextViewCreationListener
    {
        [Import]
        internal IViewTagAggregatorFactoryService? ViewTagAggregatorFactory { get; set; }

#pragma warning disable CS0649
        [Export(typeof(AdornmentLayerDefinition))]
        [Name("MyCodingPetOverlay")]
        [Order(After = PredefinedAdornmentLayers.Text)]
        [TextViewRole(PredefinedTextViewRoles.Document)]
        internal AdornmentLayerDefinition? EditorAdornmentLayer;
#pragma warning restore CS0649

        public void TextViewCreated(IWpfTextView textView)
        {
            if (textView != null)
            {
                _ = new EditorPetHost(textView, ViewTagAggregatorFactory);
            }
        }
    }
}
