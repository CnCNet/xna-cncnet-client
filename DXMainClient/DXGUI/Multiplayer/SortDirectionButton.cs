#nullable enable
using System.Collections.Generic;

using ClientCore.Sorting;

using ClientGUI;

using Microsoft.Xna.Framework.Graphics;

using Rampastring.XNAUI;

namespace DTAClient.DXGUI.Multiplayer
{
    public class SortDirectionButton : XNAClientStateButton<SortDirection>
    {
        public SortDirectionButton(WindowManager windowManager) : base(windowManager, new Dictionary<SortDirection, Texture2D>()
        {
            { SortDirection.None, AssetLoader.LoadTexture("sortAlphaNone.png") },
            { SortDirection.Asc, AssetLoader.LoadTexture("sortAlphaAsc.png") },
            { SortDirection.Desc, AssetLoader.LoadTexture("sortAlphaDesc.png") },
        })
        {
        }
    }
}
