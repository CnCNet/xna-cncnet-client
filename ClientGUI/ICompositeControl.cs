using System.Collections.Generic;

using Rampastring.XNAUI.XNAControls;

namespace ClientGUI;

/// <summary>
/// Indicates that the implementer has sub-controls that need to be exposed to INI system.
/// </summary>
/// <remarks>
/// Supported for child controls declared with <c>$CC</c>, in <see cref="INItializableWindow"/> as well as in
/// classic windows (<see cref="XNAWindow"/>), options panels and panels that read their own INI file through
/// <see cref="INILayout"/>: the INI reader reads the section of each sub-control and initializes it after the
/// composite control. A composite control that the code builds does not get this.
/// </remarks>
public interface ICompositeControl
{
    /// <summary>
    /// The sub-controls that are exposed to the INI system.
    /// </summary>
    /// <remarks>
    /// All the sub-controls should have their names set to something
    /// unique to each composite control. Utilise <see cref="XNAControl.NameChanged"/>
    /// event to set the names of the sub-controls.
    /// </remarks>
    IReadOnlyList<XNAControl> SubControls { get; }
}