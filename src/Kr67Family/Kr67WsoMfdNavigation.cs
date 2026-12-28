using UnityEngine;

namespace JpT.NuclearOption.Kr67Family
{
    internal enum Kr67WsoMfdKey { Up, Down, Left, Right, Open, Back }

    internal sealed class Kr67WsoMfdNavigation
    {
        private readonly Kr67WsoDisplay display;
        private readonly int[] shown = { 0, 3 };
        private int screen, highlighted;
        private bool pageOpen, focused;
        private Vector3Int previousAxes;

        internal Kr67WsoMfdNavigation(Kr67WsoDisplay display) => this.display = display;

        internal void Update(Rewired.Player input, bool enabled)
        {
            if (input == null || !enabled)
            {
                if (focused) display.SetNavigation(-1, highlighted, pageOpen);
                focused = false;
                return;
            }

            // Reuse the player's mapped pitch, roll and yaw inputs in the rear cockpit.
            var axes = new Vector3Int(Direction(input.GetAxisRaw("Roll")),
                Direction(input.GetAxisRaw("Pitch")), Direction(input.GetAxisRaw("Yaw")));
            if (!focused)
            {
                focused = true;
                previousAxes = axes;
                RenderFocus();
                return;
            }

            var previous = previousAxes;
            previousAxes = axes;
            if (axes.z < 0 && previous.z >= 0) Handle(Kr67WsoMfdKey.Back);
            else if (axes.x < 0 && previous.x >= 0) Handle(Kr67WsoMfdKey.Left);
            else if (axes.x > 0 && previous.x <= 0) Handle(Kr67WsoMfdKey.Right);
            else if (axes.y > 0 && previous.y <= 0) Handle(Kr67WsoMfdKey.Up);
            else if (axes.y < 0 && previous.y >= 0) Handle(Kr67WsoMfdKey.Down);
            else if (axes.z > 0 && previous.z <= 0) Handle(Kr67WsoMfdKey.Open);
        }

        internal void Activate(int monitor, float x, float y) => display.Activate(monitor, x, y);

        internal void Select(int monitor, int page)
        {
            screen = monitor;
            highlighted = page;
            Handle(Kr67WsoMfdKey.Open);
        }

        internal int Step(int monitor, int delta)
        {
            Select(monitor, (shown[monitor] + delta + 4) % 4);
            return highlighted;
        }

        internal void Handle(Kr67WsoMfdKey action)
        {
            switch (action)
            {
                case Kr67WsoMfdKey.Left:
                case Kr67WsoMfdKey.Right:
                    screen = action == Kr67WsoMfdKey.Left ? 0 : 1;
                    highlighted = shown[screen];
                    pageOpen = false;
                    break;
                case Kr67WsoMfdKey.Up:
                case Kr67WsoMfdKey.Down:
                    highlighted = (highlighted + (action == Kr67WsoMfdKey.Up ? 3 : 1)) % 4;
                    pageOpen = false;
                    break;
                case Kr67WsoMfdKey.Open:
                    shown[screen] = highlighted;
                    display.SetPage(screen, highlighted);
                    pageOpen = true;
                    break;
                case Kr67WsoMfdKey.Back:
                    highlighted = shown[screen];
                    pageOpen = false;
                    break;
            }
            RenderFocus();
        }

        private void RenderFocus() => display.SetNavigation(screen, highlighted, pageOpen);

        private static int Direction(float axis) => axis >= .55f ? 1 : axis <= -.55f ? -1 : 0;
    }
}
