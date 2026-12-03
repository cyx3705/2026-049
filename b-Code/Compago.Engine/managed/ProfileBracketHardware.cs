using static Compago.ProfileBracketSpecs;

namespace Compago;

internal sealed class ProfileBracketHardware
{
    private readonly record struct Fastener(string Face, Position ScrewSeat, Position NutBase);

    private readonly Hardware fit;
    private readonly ProfileTNutSpecs.Model nut;
    private readonly ScrewSpecs.Spec screw;
    private readonly double recess;
    private readonly double reach;
    private readonly Fastener[] fasteners;

    internal Assembly Root { get; }
    internal string ScrewDesignation => screw.Designation;

    internal ProfileBracketHardware(Geometry geometry, Model model, Shape bracket, Hardware fit)
    {
        this.fit = fit;
        nut = ProfileTNutSpecs.Resolve(fit.Type, fit.Series, fit.Slot, fit.Thread);
        var row = ScrewSpecs.ResolveRow(nut.ThreadName, fit.Head);
        var neckHeight = nut.Family.Height - nut.Family.BodyHeight;
        recess = Math.Max(0, fit.LipDepth - neckHeight);
        var grip = model.Web + recess;
        var minimumEngagement = Math.Max(4 * row.Pitch, 2 * nut.Family.Height / 3);
        var length = row.Lengths.FirstOrDefault(value => (double)value >= grip + minimumEngagement + row.Pitch / 4);
        if (length == 0)
            throw new InvalidOperationException($"{model.Id} 的配套螺丝长度超出目录。");
        screw = new(row, length);
        reach = screw.ShankLength - grip;

        var occurrences = new List<Occurrence> { new(new Part(model.Id, bracket)) };
        var placements = new List<Fastener>();
        var screwShape = Screw.Build(geometry, screw);
        var nutShape = ProfileTNut.Build(geometry, nut);
        var nutDepth = recess + nut.Family.Height;
        AddFace(model.Foot, "foot", false);
        AddFace(model.Upright, "upright", true);
        fasteners = placements.ToArray();
        Root = new($"{model.Id}-{fit.Type}-kit", occurrences.ToArray());

        void AddFace(Leg leg, string face, bool upright)
        {
            // STEP occurrences use translations. The upright part definitions carry the quarter turn.
            Shape Orient(Shape shape) => upright ? geometry.Reorient(shape, 1, 0, 0, Math.PI / 2) : shape;
            var boltPart = new Part($"{screw.ProductName}-{face}", Orient(screwShape));
            var nutPart = new Part($"{nut.Id}-{face}", Orient(nutShape));
            foreach (var hole in leg.Openings)
            {
                if (row.Diameter > hole.Width || row.HeadDiameter <= hole.Width)
                    throw new InvalidOperationException($"{model.Id} 的 {face} 安装孔无法承托所选螺丝。");
                var x = -hole.X;
                var center = hole.Center;
                var screwSeat = upright ? new Position(x, -model.Web, center) : new Position(x, -center, model.Web);
                var nutBase = upright ? new Position(x, nutDepth, center) : new Position(x, -center, -nutDepth);
                occurrences.Add(new(boltPart, screwSeat));
                occurrences.Add(new(nutPart, nutBase));
                placements.Add(new(face, screwSeat, nutBase));
            }
        }
    }

    internal object Verify(StepTree tree, List<StepNode> nodes)
    {
        using var geometry = new Geometry();
        var parts = nodes.Where(node => !node.IsAssembly).ToArray();
        var shapes = parts.Select(node =>
        {
            using var local = tree.ShapeAt(node.Index);
            return geometry.Reorient(local, 0, 0, 1, 0, node.World.X, node.World.Y, node.World.Z);
        }).ToArray();
        for (int first = 0; first < shapes.Length; first++)
        for (int second = first + 1; second < shapes.Length; second++)
        {
            using var common = new Shape(Native.Intersect(shapes[first], shapes[second]));
            Native.Check(Native.RingVolume(common, out var volume));
            if (Math.Abs(volume) > 0.0001)
                throw new InvalidOperationException($"STEP 装配零件相交：{parts[first].Path} / {parts[second].Path} ({volume:F4} mm³)。");
        }

        return new
        {
            type = fit.Type, series = fit.Series, slot_mm = fit.Slot,
            part_count = parts.Length, interference_count = 0,
            thread_representation = "nominal-major-diameter-envelope",
            nut = new { model = nut.Id, quantity = fasteners.Length },
            screw = new
            {
                designation = screw.Designation, head = screw.Head.Id, standard = screw.Head.Standard,
                length_mm = screw.Length, pitch_mm = screw.Dimensions.Pitch, quantity = fasteners.Length,
            },
            lip_depth_mm = fit.LipDepth, nut_recess_mm = Round(recess),
            nominal_engagement_mm = Round(Math.Min(reach - screw.Dimensions.Pitch / 4, nut.Family.Height)),
            tip_extension_mm = Round(Math.Max(reach - nut.Family.Height, 0)),
            mounting_positions = fasteners.Select(item => new
            {
                face = item.Face, screw_head_seat_mm = Coordinates(item.ScrewSeat), nut_base_mm = Coordinates(item.NutBase),
            }).ToArray(),
        };
    }

    private static object Coordinates(Position position) =>
        new { x = Round(position.X), y = Round(position.Y), z = Round(position.Z) };

    private static double Round(double value) => Math.Round(value, 4) + 0.0;
}
