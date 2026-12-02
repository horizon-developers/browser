using System;
using System.Collections.Generic;
using System.Text;

namespace Horizon.Core;
public class Backdrops
{
    public static readonly (BackdropKind Kind, string Name)[] BackdropOptions =
    [
        (BackdropKind.Acrylic, "Acrylic"),
        (BackdropKind.Mica, "Mica"),
        (BackdropKind.MicaAlt, "Mica Alt"),
        (BackdropKind.None, "None")
    ];
}
