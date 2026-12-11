using System.Globalization;
using System.Text.Json;
using Compago;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.InputEncoding = System.Text.Encoding.UTF8;
Console.OutputEncoding = System.Text.Encoding.UTF8;

try
{
    if (args is ["--render-mcp"])
    {
        await RenderMcp.RunAsync(Console.In, Console.Out);
        return 0;
    }

    if (args is [RenderViews.Command, var modelPath, var imagesDirectory, var renderHiddenLines])
    {
        StandardViewRenderer.Render(modelPath, imagesDirectory, bool.Parse(renderHiddenLines));
        return 0;
    }

    if (args is ["--mesh-step", var meshStep, var meshOutput])
    {
        StandardViewRenderer.Mesh(meshStep, meshOutput);
        return 0;
    }

    if (args is ["--verify", var directory])
    {
        Directory.CreateDirectory(directory);
        var baseline = BuildStep(new(20, 60), Path.Combine(directory, "bearing-d20-s60.step"));
        var rebuilt = BuildStep(new(25, 84), Path.Combine(directory, "bearing-d25-s84.step"));
        Verification.CheckRebuild(baseline, rebuilt);
        string report = $"""
            Compago 049 / C# .NET 8 / OCCT 7.9.3 / STEP AP242
            Lengths in mm. Values below were measured after STEP readback.

            {Describe("Baseline d20-s60", baseline)}
            {Describe("Rebuilt d25-s84", rebuilt)}
            PASS: parameter rebuild, geometry, hierarchical placements and reuse.
            """;
        File.WriteAllText(Path.Combine(directory, "verification.txt"), report + Environment.NewLine);
        Console.WriteLine(report);
        return 0;
    }

    if (args is ["--build", var shaft, var spacing, var output])
    {
        var input = new BearingParameters(Parse(shaft), Parse(spacing));
        Console.WriteLine(Describe("Generated", BuildStep(input, output)));
        return 0;
    }

    if (args is ["--build-report", var reportShaft, var reportSpacing, var stepPath, var reportPath])
    {
        var measured = BuildStep(new(Parse(reportShaft), Parse(reportSpacing)), stepPath);
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        File.WriteAllText(reportPath, JsonSerializer.Serialize(measured, options));
        return 0;
    }

    if (args is ["--build-nut-report", var size, var nutType, var nutStep, var nutReport])
    {
        var specification = HexNutSpecs.Resolve(size, nutType);
        var report = HexNutStep.WriteVerifiedStep(specification, nutStep);
        File.WriteAllText(nutReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-screw-report", var screwSize, var screwLength, var screwHead, var screwStep, var screwReport])
    {
        var specification = ScrewSpecs.Resolve(screwSize, screwLength, screwHead);
        var report = FastenerScrewStep.WriteVerifiedStep(specification, screwStep);
        File.WriteAllText(screwReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-lead-screw-report", var leadDiameter, var leadPitch, var leadLength, var leadStarts, var leadHand,
        .. var leadOutput] && leadOutput.Length is 2 or 3)
    {
        var endStyle = leadOutput.Length == 3 ? leadOutput[0] : TransmissionLeadScrew.DefaultEndStyle;
        var report = TransmissionLeadScrewStep.WriteVerifiedStep(Parse(leadDiameter), Parse(leadPitch), Parse(leadLength),
            int.Parse(leadStarts, CultureInfo.InvariantCulture), leadHand, leadOutput[^2], endStyle);
        File.WriteAllText(leadOutput[^1], JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-lead-screw-nut-report", var nutOutside, var leadNutLength, var leadNutStep, var leadNutReport])
    {
        var report = TransmissionLeadScrewNutStep.WriteVerifiedStep(Parse(nutOutside), Parse(leadNutLength), leadNutStep);
        File.WriteAllText(leadNutReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-shaft-report", var shaftSegments, var shaftBore, var shaftStartChamfer,
        var shaftEndChamfer, .. var shaftOutput] && shaftOutput.Length is 2 or 4)
    {
        var keyways = shaftOutput.Length == 4 ? shaftOutput[0] : null;
        var fillets = shaftOutput.Length == 4 ? shaftOutput[1] : null;
        var specification = TransmissionShaft.Resolve(shaftSegments, Parse(shaftBore), Parse(shaftStartChamfer),
            Parse(shaftEndChamfer), keyways, fillets);
        var report = TransmissionShaftStep.WriteVerifiedStep(specification, shaftOutput[^2]);
        File.WriteAllText(shaftOutput[^1], JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-sprocket-report", var sprocketChain, var sprocketTeeth, var sprocketStrands,
        var sprocketHub, var sprocketBore, var sprocketKeyway, var sprocketStep, var sprocketReport])
    {
        double? boreMm = sprocketBore == "-" ? null : Parse(sprocketBore);
        var report = TransmissionSprocketStep.WriteVerifiedStep(sprocketChain,
            int.Parse(sprocketTeeth, CultureInfo.InvariantCulture),
            int.Parse(sprocketStrands, CultureInfo.InvariantCulture),
            sprocketHub, boreMm, bool.Parse(sprocketKeyway), sprocketStep);
        File.WriteAllText(sprocketReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-chain-report", var chainCode, var chainStrands, var chainLinks,
        var chainPath, var chainClosed, var chainStep, var chainReport])
    {
        int? links = chainLinks == "-" ? null : int.Parse(chainLinks, CultureInfo.InvariantCulture);
        string? path = chainPath == "-" ? null : chainPath;
        var report = TransmissionChainStep.WriteVerifiedStep(chainCode,
            int.Parse(chainStrands, CultureInfo.InvariantCulture),
            links, path, chainClosed, chainStep);
        File.WriteAllText(chainReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-pulley-report", var pulleySection, var pulleyDia, var pulleyGrooves,
        var pulleyWidth, var pulleyStructure, var pulleyCrowned, var pulleyHub, var pulleyBore,
        var pulleyKeyway, var pulleyStep, var pulleyReport])
    {
        double? widthMm = pulleyWidth == "-" ? null : Parse(pulleyWidth);
        double? boreMm = pulleyBore == "-" ? null : Parse(pulleyBore);
        var report = TransmissionPulleyStep.WriteVerifiedStep(pulleySection, Parse(pulleyDia),
            int.Parse(pulleyGrooves, CultureInfo.InvariantCulture), widthMm, pulleyStructure,
            pulleyCrowned, pulleyHub, boreMm, bool.Parse(pulleyKeyway), pulleyStep);
        File.WriteAllText(pulleyReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-belt-report", var beltSection, var beltLength, var beltGrooves, var beltWidth,
        var beltThickness, var beltPulleyDia, var frictionPath, var beltClosed, var beltStep, var beltReport])
    {
        var report = TransmissionBeltStep.WriteVerifiedStep(beltSection, Optional(beltLength),
            int.Parse(beltGrooves, CultureInfo.InvariantCulture), Optional(beltWidth), Optional(beltThickness),
            Optional(beltPulleyDia), frictionPath == "-" ? null : frictionPath, beltClosed, beltStep);
        File.WriteAllText(beltReport, JsonSerializer.Serialize(report));
        return 0;

        static double? Optional(string value) => value == "-" ? null : Parse(value);
    }

    if (args is ["--verify-belt-pulley-fit", var fitSection, var fitDiameter, var fitGrooves, var fitBelt])
    {
        TransmissionBeltStep.VerifyPulleyFit(fitSection, Parse(fitDiameter),
            int.Parse(fitGrooves, CultureInfo.InvariantCulture), fitBelt);
        return 0;
    }

    if (args is ["--build-timing-pulley-report", var tpSection, var tpTeeth, var tpWidth,
        var tpFlange, var tpStructure, var tpHub, var tpBore, var tpKeyway, var tpStep, var tpReport])
    {
        double? widthMm = tpWidth == "-" ? null : Parse(tpWidth);
        double? boreMm = tpBore == "-" ? null : Parse(tpBore);
        var report = TransmissionTimingPulleyStep.WriteVerifiedStep(tpSection,
            int.Parse(tpTeeth, CultureInfo.InvariantCulture), widthMm, tpFlange, tpStructure,
            tpHub, boreMm, bool.Parse(tpKeyway), tpStep);
        File.WriteAllText(tpReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-timing-belt-report", var tbSection, var tbTeeth, var tbWidth,
        var tbPath, var tbClosed, var tbStep, var tbReport])
    {
        int? beltTeeth = tbTeeth == "-" ? null : int.Parse(tbTeeth, CultureInfo.InvariantCulture);
        double? widthMm = tbWidth == "-" ? null : Parse(tbWidth);
        string? beltPath = tbPath == "-" ? null : tbPath;
        var report = TransmissionTimingBeltStep.WriteVerifiedStep(tbSection, beltTeeth, widthMm, beltPath, tbClosed, tbStep);
        File.WriteAllText(tbReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-coupling-report", var cpModel, var cpBore1, var cpBore2,
        var cpBoreType, var cpKeyway, var cpStep, var cpReport])
    {
        double? bore1Mm = cpBore1 == "-" ? null : Parse(cpBore1);
        double? bore2Mm = cpBore2 == "-" ? null : Parse(cpBore2);
        var report = TransmissionCouplingStep.WriteVerifiedStep(cpModel, bore1Mm, bore2Mm, cpBoreType, bool.Parse(cpKeyway), cpStep);
        File.WriteAllText(cpReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-bearing-housing-report", var bhModel, var bhIncludeBearing, var bhEndCover,
        var bhStep, var bhReport])
    {
        var report = StandardBearingHousingStep.WriteVerifiedStep(bhModel, bool.Parse(bhIncludeBearing), bhEndCover, bhStep);
        File.WriteAllText(bhReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-gear-report", var gType, var gModule, var gTeeth, var gWidth, var gHelix, var gHand,
        var gMate, var gOuterDia, var gHeight, var gShift, var gStructure, var gHub, var gBore, var gKeyway,
        var gStep, var gReport])
    {
        double? OptDouble(string s) => s == "-" ? null : Parse(s);
        int? OptInt(string s) => s == "-" ? null : int.Parse(s, CultureInfo.InvariantCulture);
        string? OptStr(string s) => s == "-" ? null : s;
        var report = TransmissionGearStep.WriteVerifiedStep(
            gType,
            Parse(gModule),
            int.Parse(gTeeth, CultureInfo.InvariantCulture),
            OptDouble(gWidth),
            OptDouble(gHelix),
            OptStr(gHand),
            OptInt(gMate),
            OptDouble(gOuterDia),
            OptDouble(gHeight),
            Parse(gShift),
            gStructure,
            gHub,
            OptDouble(gBore),
            bool.Parse(gKeyway),
            gStep);
        File.WriteAllText(gReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--verify-washers", var washerDirectory])
    {
        FastenerWasherStep.VerifyAll(washerDirectory);
        return 0;
    }

    if (args is ["--build-washer-report", var washerSize, var washerType, var washerStep, var washerReport])
    {
        var specification = WasherSpecs.Resolve(washerSize, washerType);
        var report = FastenerWasherStep.WriteVerifiedStep(specification, washerStep);
        File.WriteAllText(washerReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-bearing-family-report", var bearingType, var bearingSize, var closure, var bearingStep, var bearingReport])
    {
        var specification = BearingSpecs.Resolve(bearingType, bearingSize, closure);
        var report = StandardBearingStep.WriteVerifiedStep(specification, bearingStep);
        File.WriteAllText(bearingReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-ring-report", var ringType, var ringSize, var ringStep, var ringReport])
    {
        var selection = RingSpecs.Resolve(ringType, ringSize);
        File.WriteAllText(ringReport, JsonSerializer.Serialize(FastenerRingStep.WriteVerifiedStep(selection, ringStep)));
        return 0;
    }

    if (args is ["--build-o-ring-report", var series, var oRingSize, var oRingStep, var oRingReport])
    {
        var selection = ORingSpecs.Resolve(series, oRingSize);
        File.WriteAllText(oRingReport, JsonSerializer.Serialize(SealORingStep.WriteVerifiedStep(selection, oRingStep)));
        return 0;
    }

    if (args is ["--build-seal-report", var sealType, var sealSize, var sealStep, var sealReport])
    {
        var selection = SealSpecs.Resolve(sealType, sealSize);
        File.WriteAllText(sealReport, JsonSerializer.Serialize(ReciprocatingSealStep.WriteVerifiedStep(selection, sealStep)));
        return 0;
    }

    if (args is ["--list-specs", var specKind])
    {
        var payload = specKind switch
        {
            "profiles" => JsonSerializer.Serialize(AluminumProfileSpecs.All, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
            "seals" => JsonSerializer.Serialize(new { Rows = SealSpecs.Rows.Select(r => new { r.Type, r.Size }) }),
            "key-pins" => JsonSerializer.Serialize(KeyPinSpecs.Families.Select(f => new
            {
                kind = f.Kind,
                types = f.Types,
                rows = f.Rows.ToDictionary(kv => kv.Key, kv => new { l = kv.Value.Lengths }),
            })),
            _ => throw new ArgumentException($"Unknown spec catalog {specKind}."),
        };
        Console.WriteLine(payload);
        return 0;
    }

    if (args is ["--build-key-pin-report", var kind, var type, var partSize, var length, var step, var json])
    {
        var spec = KeyPinSpecs.Resolve(kind, type, partSize, length == "-" ? null : length);
        File.WriteAllText(json, JsonSerializer.Serialize(KeyPinStep.WriteVerifiedStep(spec, step)));
        return 0;
    }

    if (args is ["--build-aluminum-profile-report", var profileSection, var profileLength, var profileStep, var profileReport])
    {
        var lengthMm = Parse(profileLength);
        var section = AluminumProfileSpecs.Resolve(profileSection, lengthMm);
        var report = ProfileAluminumStep.WriteVerifiedStep(section, lengthMm, profileStep);
        File.WriteAllText(profileReport, JsonSerializer.Serialize(report));
        return 0;
    }

    if (args is ["--build-bracket-report", var model, var bracketStep, var bracketReport])
    {
        var spec = ProfileBracketSpecs.Resolve(model);
        File.WriteAllText(bracketReport, JsonSerializer.Serialize(ProfileBracketStep.WriteVerifiedStep(spec, bracketStep)));
        return 0;
    }

    if (args is ["--build-bracket-kit-report", var kitModel, var kitType, var kitStep, var kitReport])
    {
        var spec = ProfileBracketSpecs.Resolve(kitModel);
        var mount = ProfileBracketSpecs.ResolveHardware(spec, kitType);
        File.WriteAllText(kitReport, JsonSerializer.Serialize(ProfileBracketStep.WriteVerifiedStep(spec, kitStep, mount)));
        return 0;
    }

    if (args is ["--build-profile-t-nut-report", var profileNutType, var nutSeries, var nutSlot, var nutThread,
        var profileNutStep, var profileNutReport])
    {
        var selection = ProfileTNutSpecs.Resolve(profileNutType, Parse(nutSeries), Parse(nutSlot), Parse(nutThread));
        File.WriteAllText(profileNutReport, JsonSerializer.Serialize(ProfileTNutStep.WriteVerifiedStep(selection, profileNutStep)));
        return 0;
    }

    if (args is ["--build-leveling-foot-report", var footDia, var footThread, var footLength, var footStep, var footReport])
    {
        var spec = LevelingFootSpecs.Resolve(Parse(footDia), Parse(footThread), Parse(footLength));
        File.WriteAllText(footReport, JsonSerializer.Serialize(ProfileLevelingFootStep.WriteVerifiedStep(spec, footStep)));
        return 0;
    }

    if (args is ["--build-machine-frame-report", var frameLength, var frameWidth, var frameHeight, var frameMode,
        var framePitch, var frameRatio, .. var frameOutput] && frameOutput.Length is 2 or 3)
    {
        var frameScrewHead = frameOutput.Length == 3 ? frameOutput[0] : ProfileMachineFrameSpecs.Countersunk;
        var layout = ProfileMachineFrameSpecs.Resolve(Parse(frameLength), Parse(frameWidth), Parse(frameHeight),
            frameMode, framePitch == "-" ? null : Parse(framePitch), frameRatio == "-" ? null : Parse(frameRatio),
            frameScrewHead);
        File.WriteAllText(frameOutput[^1], JsonSerializer.Serialize(ProfileMachineFrameStep.WriteVerifiedStep(layout, frameOutput[^2])));
        return 0;
    }

    Console.Error.WriteLine("       Compago --build-key-pin-report <key|pin> <type> <size> <length|-> <path.step> <report.json>");
    Console.Error.WriteLine("Usage: Compago --verify <directory>");
    Console.Error.WriteLine("       Compago --render-step <model.step> <new-output-directory> <true|false>");
    Console.Error.WriteLine("       Compago --mesh-step <model.step> <preview.stl>");
    Console.Error.WriteLine("       Compago --render-mcp");
    Console.Error.WriteLine("       Compago --build <shaft-diameter-mm> <bearing-spacing-mm> <path.step>");
    Console.Error.WriteLine("       Compago --build-screw-report <size> <length-mm> <head> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-lead-screw-report <diameter-mm> <pitch-mm> <length-mm> <starts> <right|left> [plain|mounted] <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-lead-screw-nut-report <outside-mm> <length-mm> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-shaft-report <segments> <bore-mm> <start-chamfer-mm> <end-chamfer-mm> [<keyways|-> <shoulder-fillets|->] <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-sprocket-report <chain> <teeth> <strands> <a|b|c> <bore-mm|-> <true|false> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-chain-report <chain> <strands> <links|-> <path|-> <auto|true|false> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-washer-report <size> <type> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --verify-washers <output-directory>");
    Console.Error.WriteLine("       Compago --build-bearing-family-report <type> <size> <closure> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-bearing-housing-report <model> <true|false> <none|through|closed> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-gear-report <type> <module> <teeth> <width|-> <helix|-> <hand|-> <mate|-> <outer|-> <height|-> <shift> <structure> <hub> <bore|-> <keyway> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-aluminum-profile-report <section> <length-mm> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-bracket-report <model> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-bracket-kit-report <model> <gb|eu> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-profile-t-nut-report <gb|eu> <series> <slot-mm> <thread-mm> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-leveling-foot-report <base-diameter-mm> <thread-mm> <thread-length-mm> <path.step> <report.json>");
    Console.Error.WriteLine("       Compago --build-machine-frame-report <length-mm> <width-mm> <height-mm> <mode> <bay-length-mm|-> <bay-ratio|-> [countersunk|cap] <path.step> <report.json>");
    return 2;
}
catch (Exception error)
{
    Console.Error.WriteLine($"Compago: {error.Message}");
    return 1;
}

static Measurements BuildStep(BearingParameters parameters, string path)
{
    using var model = BearingPedestal.Build(parameters);
    path = Path.GetFullPath(path);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    model.WriteStep(path);
    var measured = Verification.ReadStep(model, path);
    Verification.CheckCase(measured, parameters);
    return measured;
}

static double Parse(string number) => double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture);

static string Describe(string label, Measurements m) => $"""
    {label}
      shaft_diameter_mm: {m.ShaftDiameter:F2}
      inner_bore_mm: {m.InnerBore:F2}
      shaft_origin_z_mm: {m.ShaftOrigin:F2}
      journal_length_mm: {m.JournalLength:F2}
      housing_height_mm: {m.HousingHeight:F2}
      lower_ring_z_mm: {m.LowerRingZ:F2}
      upper_ring_z_mm: {m.UpperRingZ:F2}
      upper_rolling_set_z_mm: {m.UpperBallsZ:F2}
      bearing_spacing_mm: {m.UpperRingZ - m.LowerRingZ:F2}
      step_tree: {m.AssemblyCount} assembly nodes, {m.PartCount} solid occurrences, {m.PartDefinitions} part definitions
    """;
