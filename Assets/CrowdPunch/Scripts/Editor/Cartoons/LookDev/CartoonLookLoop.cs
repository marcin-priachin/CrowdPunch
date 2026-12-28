using CrowdPunch.Editor.Marketing;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Cartoons
{
    // Build the loop one frame per editor tick. Mesh refinement can take longer than a frame,
    // so play from the finished cache to preserve the timing of the performance.
    internal sealed class CartoonLookLoop
    {
        Texture2D[] images = System.Array.Empty<Texture2D>();
        int first;
        int ready;
        double start;
        public bool Running { get; private set; }
        public Texture2D Current { get; private set; }
        public string Label => ready > 0 && ready == images.Length ? Running ? "Pause" : "Play loop"
            : Running ? $"Stop  {ready} / {images.Length}" : ready > 0 ? "Resume render" : "Render loop";

        public void Start(int frame, int firstFrame, int lastFrame)
        {
            int count = (lastFrame - firstFrame + 2) / 2;
            if (first != firstFrame || images.Length != count)
            {
                Clear();
                first = firstFrame;
                images = new Texture2D[count];
            }
            Running = true;
            start = EditorApplication.timeSinceStartup - (frame - first) / 60d;
        }

        public int Advance(CartoonLookScene shot, MarketingComposition art)
        {
            int index;
            if (ready < images.Length)
            {
                index = ready;
                var image = shot.Render(art, first + index * 2, 640, false);
                image.Apply(false, true);
                images[ready++] = image;
                if (ready == images.Length) start = EditorApplication.timeSinceStartup;
            }
            else
            {
                index = (int)((EditorApplication.timeSinceStartup - start) * 30) % images.Length;
            }
            Current = images[index];
            return first + index * 2;
        }

        public void Pause()
        {
            Running = false;
            Current = null;
        }

        public void Clear()
        {
            Pause();
            while (ready > 0)
            {
                Object.DestroyImmediate(images[--ready]);
                images[ready] = null;
            }
        }
    }
}
