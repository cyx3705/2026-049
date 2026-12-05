namespace Compago;

internal static class StandardBearingStep
{
    internal static object WriteVerifiedStep(BearingSpecs.Spec specification, string path) => specification.Type switch
    {
        BearingSpecs.DeepGrooveBall or BearingSpecs.FlangedMiniatureBall or BearingSpecs.InstrumentPrecisionBall
            or BearingSpecs.MagnetoE or BearingSpecs.MagnetoEn
            => DeepGrooveBearingStep.WriteVerifiedStep(specification, path),
        BearingSpecs.AngularContactBall or BearingSpecs.CylindricalRoller or BearingSpecs.InstrumentPrecisionRoller
            => OpenBearingStep.WriteVerifiedStep(specification, path),
        BearingSpecs.SelfAligningBall or BearingSpecs.SphericalRoller or BearingSpecs.DoubleRowAngularContactBall
            or BearingSpecs.DoubleRowDeepGrooveBall or BearingSpecs.CylindricalRollerNn or BearingSpecs.CylindricalRollerNnu
            => DoubleRowBearingStep.WriteVerifiedStep(specification, path),
        BearingSpecs.ThrustCylindricalRoller or BearingSpecs.ThrustNeedleRoller or BearingSpecs.ThrustSphericalRoller
            => ThrustRollerBearingStep.WriteVerifiedStep(specification, path),
        BearingSpecs.NeedleRollerRna or BearingSpecs.NeedleRollerHk or BearingSpecs.NeedleRollerK
            => RadialNeedleBearingStep.WriteVerifiedStep(specification, path),
        _ => CatalogBearingStep.WriteVerifiedStep(specification, path),
    };
}
