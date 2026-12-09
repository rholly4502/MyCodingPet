using System;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.Shell;

namespace MyCodingPet.ToolWindows
{
    [Guid("C9E8D7F6-4B3A-4210-9F8E-7D6C5B4A3210")]
    public sealed class PetToolWindow : ToolWindowPane
    {
        public PetToolWindow() : base(null)
        {
            Caption = "My Coding Pet";
            Content = new PetToolWindowControl();
        }
    }
}
