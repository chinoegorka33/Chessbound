using System;

namespace ClassicChess
{
    [Flags]
    internal enum GraphicEffects
    {
        None = 0, Background = 1, Ambient = 2, PieceMotion = 4, Battle = 8, Transitions = 16, Icons = 32,
        All = Background | Ambient | PieceMotion | Battle | Transitions | Icons
    }

    internal static class GraphicsOptions
    {
        public const GraphicEffects Balanced = GraphicEffects.Background | GraphicEffects.PieceMotion |
            GraphicEffects.Transitions | GraphicEffects.Icons;
    }
}
