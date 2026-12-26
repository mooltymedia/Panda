using System.Windows.Media;

namespace Panda.Services;

public static class IconGeometry
{
    public const double Size = 24;

    private static readonly Dictionary<string, string> Paths = new(StringComparer.Ordinal)
    {
        ["home"] = "M4,11 L12,4 l8,7 v8 a1,1 0 0 1 -1,1 h-4 v-6 h-6 v6 H5 a1,1 0 0 1 -1,-1 z",
        ["kitchen"] = "M5,11 h14 v5 a4,4 0 0 1 -4,4 H9 a4,4 0 0 1 -4,-4 z M3,13 h2 M19,13 h2 M9,4 q1.5,1.5 0,3.5 M13,4 q1.5,1.5 0,3.5",
        ["laundry"] = "M8.5,4 L4,7 l2,3.5 l2,-1 V20 h8 V9.5 l2,1 L20,7 l-4.5,-3 Q12,7 8.5,4 z",
        ["bathroom"] = "M12,3 c-4,5.5 -6,8.5 -6,11.5 a6,6 0 0 0 12,0 c0,-3 -2,-6 -6,-11.5 z M9.5,15 a2.5,2.5 0 0 0 2.5,2.5",
        ["shopping"] = "M3,5 h2 l2.5,10 h9.5 l2,-7 H6.3 M7.6,19 a1.4,1.4 0 1 0 2.8,0 a1.4,1.4 0 1 0 -2.8,0 M14.6,19 a1.4,1.4 0 1 0 2.8,0 a1.4,1.4 0 1 0 -2.8,0",
        ["living-room"] = "M6,11 V8 a2,2 0 0 1 2,-2 h8 a2,2 0 0 1 2,2 v3 M3,13 a2,2 0 0 1 4,0 v2 h10 v-2 a2,2 0 0 1 4,0 v5 H3 z M6,18 v2 M18,18 v2",
        ["outdoors"] = "M5,19 C5,10 10,5 19,5 c0,9 -5,14 -14,14 z M5,19 l8,-8",
        ["children"] = "M10,3 h4 v3 h-4 z M8.5,8 h7 l1,3 v8 a2,2 0 0 1 -2,2 h-5 a2,2 0 0 1 -2,-2 v-8 z M7.5,14 h4 M7.5,17 h3",
        ["pets"] = "M7.5,16 a4.5,3.8 0 1 0 9,0 a4.5,3.8 0 1 0 -9,0 M4.2,11 a1.8,1.8 0 1 0 3.6,0 a1.8,1.8 0 1 0 -3.6,0 M8.2,7 a1.8,1.8 0 1 0 3.6,0 a1.8,1.8 0 1 0 -3.6,0 M12.2,7 a1.8,1.8 0 1 0 3.6,0 a1.8,1.8 0 1 0 -3.6,0 M16.2,11 a1.8,1.8 0 1 0 3.6,0 a1.8,1.8 0 1 0 -3.6,0",
        ["paperwork"] = "M7,3 h7 l4,4 v13 a1,1 0 0 1 -1,1 H7 a1,1 0 0 1 -1,-1 V4 a1,1 0 0 1 1,-1 z M14,3 v4 h4 M9,12 h6 M9,16 h6",
        ["sport"] = "M4,9 v6 M7,7 v10 M17,7 v10 M20,9 v6 M7,12 h10",
        ["week"] = "M7,5 h10 a3,3 0 0 1 3,3 v9 a3,3 0 0 1 -3,3 H7 a3,3 0 0 1 -3,-3 V8 a3,3 0 0 1 3,-3 z M4,10 h16 M8,3 v4 M16,3 v4 M8.5,15 l2,2 l4.5,-4.5",
        ["ranking"] = "M8,4 h8 v5 a4,4 0 0 1 -8,0 z M8,6 H5 a3,3 0 0 0 3,4 M16,6 h3 a3,3 0 0 1 -3,4 M12,13 v4 M8,20 h8 M9.5,17 h5",
        ["household"] = "M5.8,9 a3.2,3.2 0 1 0 6.4,0 a3.2,3.2 0 1 0 -6.4,0 M14,10 a2.5,2.5 0 1 0 5,0 a2.5,2.5 0 1 0 -5,0 M3.5,19 c0.4,-3.2 2.6,-5 5.5,-5 s5.1,1.8 5.5,5 M15,14.2 c2.8,-0.3 5,1.3 5.5,4.3",
        ["moon"] = "M20,14.5 A8,8 0 1 1 9.5,4 a6.5,6.5 0 0 0 10.5,10.5 z",
        ["sun"] = "M8,12 a4,4 0 1 0 8,0 a4,4 0 1 0 -8,0 M12,2 v2 M12,20 v2 M2,12 h2 M20,12 h2 M4.9,4.9 l1.4,1.4 M17.7,17.7 l1.4,1.4 M4.9,19.1 l1.4,-1.4 M17.7,6.3 l1.4,-1.4",
        ["check"] = "M5,12.5 l4.5,4.5 L19,7.5",
        ["close"] = "M6,6 L18,18 M18,6 L6,18",
        ["previous"] = "M14.5,5 L8,12 l6.5,7",
        ["next"] = "M9.5,5 L16,12 l-6.5,7",
        ["plus"] = "M12,5 v14 M5,12 h14",
        ["minus"] = "M5,12 h14",
        ["settings"] = "M4,7 h9 M17,7 h3 M4,17 h3 M11,17 h9 M13,7 a2,2 0 1 0 4,0 a2,2 0 1 0 -4,0 M7,17 a2,2 0 1 0 4,0 a2,2 0 1 0 -4,0",
        ["info"] = "M3,12 a9,9 0 1 0 18,0 a9,9 0 1 0 -18,0 M12,11 v6 M12,7.4 v0.4",
        ["eye"] = "M2.5,12 C5,7.5 8.2,5.5 12,5.5 s7,2 9.5,6.5 c-2.5,4.5 -5.7,6.500 -9.5,6.500 s-7,-2 -9.5,-6.500 z M9,12 a3,3 0 1 0 6,0 a3,3 0 1 0 -6,0",
    };

    private static readonly Dictionary<string, Geometry> Cache = new(StringComparer.Ordinal);

    public static Geometry? Find(string? key)
    {
        if (string.IsNullOrEmpty(key) || !Paths.TryGetValue(key, out var path))
        {
            return null;
        }

        if (!Cache.TryGetValue(key, out var geometry))
        {
            geometry = Geometry.Parse(path);
            geometry.Freeze();
            Cache[key] = geometry;
        }

        return geometry;
    }
}
