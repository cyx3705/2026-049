namespace Compago;

internal static partial class WasherSpecs
{
    internal sealed record ToolboxForm(string Template, int SlotSide, double SlotAngleDeg, double SlotOffset);
    internal sealed record ToolboxGeometry(ToolboxForm Form, double SlotWidth, double ReferenceDepth, double ReferenceVolume);

    // Reference depth and volume were measured after a separate SOLIDWORKS rebuild for each size.
    private static IEnumerable<Spec> ToolboxSpecs()
    {

        var springStandard1987 = new Family("spring_standard_1987", "标准型弹簧垫圈", "GB/T 93-1987", "Spring lock washers--Normal type GB");
        var springStandard1987Form = new ToolboxForm(springStandard1987.Reference, 1, 30, 0);
        yield return new(springStandard1987, 2m, 2.35m, 3.35m, 0.5m, 1.25m, new(springStandard1987Form, 0.25, 3.3500001, 2.16595789513));
        yield return new(springStandard1987, 2.5m, 2.85m, 4.15m, 0.65m, 1.63m, new(springStandard1987Form with { SlotAngleDeg = 30.510237 }, 0.33, 4.1500001, 4.48311769038));
        yield return new(springStandard1987, 3m, 3.4m, 5m, 0.8m, 2m, new(springStandard1987Form, 0.4, 5.0000001, 8.14774115184));
        yield return new(springStandard1987, 4m, 4.4m, 6.6m, 1.1m, 2.75m, new(springStandard1987Form, 0.55, 6.6000001, 20.1352238728));
        yield return new(springStandard1987, 5m, 5.4m, 8m, 1.3m, 3.25m, new(springStandard1987Form, 0.65, 8.0000001, 34.2982083551));
        yield return new(springStandard1987, 6m, 6.68m, 9.88m, 1.6m, 4m, new(springStandard1987Form, 0.8, 9.8800001, 64.216521674));
        yield return new(springStandard1987, 8m, 8.68m, 12.88m, 2.1m, 5.25m, new(springStandard1987Form, 1.05, 12.8800001, 143.980011333));
        yield return new(springStandard1987, 10m, 10.9m, 16.1m, 2.6m, 6.5m, new(springStandard1987Form, 1.3, 16.1000001, 276.510083141));
        yield return new(springStandard1987, 12m, 12.9m, 19.1m, 3.1m, 7.75m, new(springStandard1987Form, 1.55, 19.1000001, 465.775650004));
        yield return new(springStandard1987, 14m, 14.9m, 22.1m, 3.6m, 9m, new(springStandard1987Form, 1.8, 22.1000001, 726.171600406));
        yield return new(springStandard1987, 16m, 16.9m, 25.1m, 4.1m, 10.25m, new(springStandard1987Form, 2.05, 25.1000001, 1069.04385314));
        yield return new(springStandard1987, 18m, 19.04m, 28.04m, 4.5m, 11.25m, new(springStandard1987Form, 2.25, 28.0400001, 1444.71370111));
        yield return new(springStandard1987, 20m, 21.04m, 31.04m, 5m, 12.5m, new(springStandard1987Form, 2.5, 31.0400001, 1972.6960074));
        yield return new(springStandard1987, 22m, 23.34m, 34.34m, 5.5m, 13.75m, new(springStandard1987Form, 2.75, 34.3400001, 2644.29082738));
        yield return new(springStandard1987, 24m, 25.5m, 37.5m, 6m, 15m, new(springStandard1987Form, 3, 37.5000001, 3437.32829843));
        yield return new(springStandard1987, 27m, 28.5m, 42.1m, 6.8m, 17m, new(springStandard1987Form, 3.4, 42.1000001, 4945.60605004));
        yield return new(springStandard1987, 30m, 31.5m, 46.5m, 7.5m, 18.75m, new(springStandard1987Form, 3.75, 46.5000001, 6647.24272335));
        yield return new(springStandard1987, 33m, 34.7m, 51.7m, 8.5m, 21.25m, new(springStandard1987Form, 4.25, 51.7000001, 9449.35947034));
        yield return new(springStandard1987, 36m, 37.7m, 55.7m, 9m, 22.5m, new(springStandard1987Form, 4.5, 55.7000001, 11460.9802531));
        yield return new(springStandard1987, 39m, 40.7m, 60.7m, 10m, 25m, new(springStandard1987Form, 5, 60.7000001, 15347.8822969));
        yield return new(springStandard1987, 42m, 43.7m, 64.7m, 10.5m, 26.25m, new(springStandard1987Form, 5.25, 64.7000001, 18101.4443769));
        yield return new(springStandard1987, 45m, 46.7m, 68.7m, 11m, 27.5m, new(springStandard1987Form, 5.5, 68.7000001, 21161.9316694));
        yield return new(springStandard1987, 48m, 49.7m, 73.7m, 12m, 30m, new(springStandard1987Form, 6, 73.7000001, 26910.3291754));

        var springLight = new Family("spring_light", "轻型弹簧垫圈", "GB/T 859-1987", "Single coil lock washers Light type GB");
        var springLightForm = new ToolboxForm(springLight.Reference, 1, 30, 0);
        yield return new(springLight, 3m, 3.4m, 5.4m, 0.6m, 1.5m, new(springLightForm, 0.3, 5.4000001, 8.08550182382));
        yield return new(springLight, 4m, 4.4m, 6.8m, 0.8m, 2m, new(springLightForm, 0.4, 6.8000001, 16.4447335193));
        yield return new(springLight, 5m, 5.4m, 8.4m, 1.1m, 2.75m, new(springLightForm, 0.55, 8.4000001, 34.7159997533));
        yield return new(springLight, 6m, 6.68m, 10.68m, 1.3m, 3.25m, new(springLightForm, 0.65, 10.6800001, 68.9428296003));
        yield return new(springLight, 8m, 8.68m, 13.68m, 1.6m, 4m, new(springLightForm, 0.8, 13.6800001, 136.788047464));
        yield return new(springLight, 10m, 10.9m, 16.9m, 2m, 5m, new(springLightForm, 1, 16.9000001, 255.063751427));
        yield return new(springLight, 12m, 12.9m, 19.9m, 2.5m, 6.25m, new(springLightForm, 1.25, 19.9000001, 438.154483816));
        yield return new(springLight, 14m, 14.9m, 22.9m, 3m, 7.5m, new(springLightForm, 1.5, 22.9000001, 691.666994537));
        yield return new(springLight, 16m, 16.9m, 25.9m, 3.2m, 8m, new(springLightForm, 1.6, 25.9000001, 941.439038859));
        yield return new(springLight, 18m, 19.04m, 29.04m, 3.6m, 9m, new(springLightForm, 1.8, 29.0400001, 1321.919257));
        yield return new(springLight, 20m, 21.04m, 32.04m, 4m, 10m, new(springLightForm, 2, 32.0400001, 1783.37093846));
        yield return new(springLight, 22m, 23.34m, 35.34m, 4.5m, 11.25m, new(springLightForm, 2.25, 35.3400001, 2418.36543811));
        yield return new(springLight, 24m, 25.5m, 39.5m, 5m, 12.5m, new(springLightForm, 2.5, 39.5000001, 3472.24371424));
        yield return new(springLight, 27m, 28.5m, 44.5m, 5.5m, 13.75m, new(springLightForm, 2.75, 44.5000001, 4905.30492212));
        yield return new(springLight, 30m, 31.5m, 49.5m, 6m, 15m, new(springLightForm, 3, 49.5000001, 6683.11695651));

        var saddleElastic = new Family("saddle_elastic", "鞍形弹性垫圈", "GB/T 860-1987", "Curved spring washers GB");
        var saddleElasticForm = new ToolboxForm(saddleElastic.Reference, 0, 0, 0);
        yield return new(saddleElastic, 2m, 2.45m, 4.5m, 1m, null, new(saddleElasticForm, 0, 4.5, 11.189960333));
        yield return new(saddleElastic, 2.5m, 2.95m, 5.5m, 1.1m, null, new(saddleElasticForm, 0, 5.5, 18.6157036184));
        yield return new(saddleElastic, 3m, 3.5m, 6m, 1.3m, null, new(saddleElasticForm, 0, 6, 24.2491682949));
        yield return new(saddleElastic, 4m, 4.6m, 8m, 1.6m, null, new(saddleElasticForm, 0, 8, 53.8343317119));
        yield return new(saddleElastic, 5m, 5.6m, 10m, 1.8m, null, new(saddleElasticForm, 0, 10, 97.0375138841));
        yield return new(saddleElastic, 6m, 6.76m, 11m, 2.2m, null, new(saddleElasticForm, 0, 11, 130.113206651));
        yield return new(saddleElastic, 8m, 8.76m, 15m, 3.4m, null, new(saddleElasticForm, 0, 15, 395.913056647));
        yield return new(saddleElastic, 10m, 10.93m, 18m, 4m, null, new(saddleElasticForm, 0, 18, 642.565967561));

        var waveElastic = new Family("wave_elastic", "波形弹性垫圈", "GB/T 955-1987", "Wave spring washers GB");
        var waveElasticForm = new ToolboxForm(waveElastic.Reference, 0, 0, 0);
        yield return new(waveElastic, 3m, 3.5m, 8m, 1.6m, null, new(waveElasticForm, 0, 8, 65.0309679293));
        yield return new(waveElastic, 4m, 4.6m, 9m, 2m, null, new(waveElasticForm, 0, 9, 93.9964521954));
        yield return new(waveElastic, 5m, 5.6m, 11m, 2.2m, null, new(waveElasticForm, 0, 11, 154.886801007));
        yield return new(waveElastic, 6m, 6.76m, 12m, 2.6m, null, new(waveElasticForm, 0, 12, 200.736963486));
        yield return new(waveElastic, 8m, 8.76m, 15m, 3m, null, new(waveElasticForm, 0, 15, 349.335049983));
        yield return new(waveElastic, 10m, 10.93m, 21m, 4.2m, null, new(waveElasticForm, 0, 21, 1060.63892343));
        yield return new(waveElastic, 12m, 13.43m, 24m, 5m, null, new(waveElasticForm, 0, 24, 1553.65540458));
        yield return new(waveElastic, 14m, 15.43m, 28m, 5.9m, null, new(waveElasticForm, 0, 28, 2529.68822977));
        yield return new(waveElastic, 16m, 17.43m, 30m, 6.3m, null, new(waveElasticForm, 0, 30, 2949.97838037));
        yield return new(waveElastic, 18m, 19.52m, 34m, 6.5m, null, new(waveElasticForm, 0, 34, 3956.28805344));
        yield return new(waveElastic, 20m, 21.52m, 36m, 7.4m, null, new(waveElasticForm, 0, 36, 4840.70971993));
        yield return new(waveElastic, 22m, 23.52m, 40m, 7.8m, null, new(waveElasticForm, 0, 40, 6412.86623068));
        yield return new(waveElastic, 24m, 25.52m, 44m, 8.2m, null, new(waveElasticForm, 0, 44, 8273.99900008));
        yield return new(waveElastic, 27m, 28.52m, 50m, 9.4m, null, new(waveElasticForm, 0, 50, 12451.8047728));
        yield return new(waveElastic, 30m, 31.62m, 56m, 10m, null, new(waveElasticForm, 0, 56, 16777.4839293));

        var saddleSpring = new Family("saddle_spring", "鞍形弹簧垫圈", "GB/T 7245-1987", "Curved single coil spring lock washers GB");
        var saddleSpringForm = new ToolboxForm(saddleSpring.Reference, -1, 0, -0.15);
        yield return new(saddleSpring, 3m, 3.4m, 5.4m, 0.6m, 1.3m, new(saddleSpringForm, 0.48, 5.39583011334, 8.00493884669));
        yield return new(saddleSpring, 4m, 4.4m, 6.8m, 0.8m, 1.4m, new(saddleSpringForm, 0.64, 6.79668956486, 16.2721737146));
        yield return new(saddleSpring, 5m, 5.4m, 8.4m, 1.1m, 1.7m, new(saddleSpringForm, 0.88, 8.39732057389, 34.3052969158));
        yield return new(saddleSpring, 6m, 6.68m, 10.68m, 1.3m, 2.2m, new(saddleSpringForm, 1.04, 10.6778928427, 68.1778735596));
        yield return new(saddleSpring, 8m, 8.68m, 13.68m, 1.6m, 2.75m, new(saddleSpringForm, 1.28, 13.6783550654, 135.338852137));
        yield return new(saddleSpring, 10m, 10.9m, 16.9m, 2m, 3.15m, new(saddleSpringForm, 1.6, 16.8986685341, 252.341060313));
        yield return new(saddleSpring, 12m, 12.9m, 19.9m, 2.5m, 3.65m, new(saddleSpringForm, 2, 19.8988692825, 433.170783157));
        yield return new(saddleSpring, 14m, 14.9m, 22.9m, 3m, 4.3m, new(saddleSpringForm, 2.4, 22.8990174251, 683.438176007));
        yield return new(saddleSpring, 16m, 16.9m, 25.9m, 3.2m, 5.1m, new(saddleSpringForm, 2.56, 25.899131245, 930.934046536));
        yield return new(saddleSpring, 18m, 19.04m, 29.04m, 3.6m, 5.1m, new(saddleSpringForm, 2.88, 29.0392251859, 1307.1365373));
        yield return new(saddleSpring, 20m, 21.04m, 32.04m, 4m, 5.9m, new(saddleSpringForm, 3.2, 32.0392977374, 1763.27887474));
        yield return new(saddleSpring, 22m, 23.34m, 35.34m, 4.5m, 5.9m, new(saddleSpringForm, 3.6, 35.3393633162, 2390.58506224));
        yield return new(saddleSpring, 24m, 25.5m, 39.5m, 5m, 7.5m, new(saddleSpringForm, 4, 39.4994303715, 3432.20075766));
        yield return new(saddleSpring, 27m, 28.5m, 44.5m, 5.5m, 7.5m, new(saddleSpringForm, 4.4, 44.4994943763, 4849.97167494));
        yield return new(saddleSpring, 30m, 31.5m, 49.5m, 6m, 10.5m, new(saddleSpringForm, 4.8, 49.4995454504, 6609.07728325));

        var waveSpring = new Family("wave_spring", "波形弹簧垫圈", "GB/T 7246-1987", "Wave single coil spring lock washers GB");
        var waveSpringForm = new ToolboxForm(waveSpring.Reference, -1, 0, -0.15);
        yield return new(waveSpring, 3m, 3.1m, 5.1m, 0.6m, 1.1m, new(waveSpringForm, 0.48, 5.09558441227, 7.43931061562));
        yield return new(waveSpring, 4m, 4.1m, 6.5m, 0.8m, 1.2m, new(waveSpringForm, 0.64, 6.49653661615, 15.3670665365));
        yield return new(waveSpring, 5m, 5.1m, 8.1m, 1.1m, 1.5m, new(waveSpringForm, 0.88, 8.09722126897, 32.7492278455));
        yield return new(waveSpring, 6m, 6.1m, 10.1m, 1.3m, 2m, new(waveSpringForm, 1.04, 10.0977717856, 63.4374952632));
        yield return new(waveSpring, 8m, 8.1m, 13.1m, 1.6m, 2.45m, new(waveSpringForm, 1.28, 13.0982822175, 128.04630562));
        yield return new(waveSpring, 10m, 10.2m, 16.2m, 2m, 2.85m, new(waveSpringForm, 1.6, 16.198610992, 239.138379159));
        yield return new(waveSpring, 12m, 12.2m, 19.2m, 2.5m, 3.35m, new(waveSpringForm, 2, 19.1988280535, 413.913908134));
        yield return new(waveSpring, 14m, 14.2m, 22.2m, 3m, 3.9m, new(waveSpringForm, 2.4, 22.1989864402, 657.025354569));
        yield return new(waveSpring, 16m, 16.2m, 25.2m, 3.2m, 4.5m, new(waveSpringForm, 2.56, 25.1991071112, 899.243350881));
        yield return new(waveSpring, 18m, 18.2m, 28.2m, 3.6m, 4.5m, new(waveSpringForm, 2.88, 28.1992021051, 1259.59951164));
        yield return new(waveSpring, 20m, 20.2m, 31.2m, 4m, 5.1m, new(waveSpringForm, 3.2, 31.1992788295, 1705.17669086));
        yield return new(waveSpring, 22m, 22.5m, 34.5m, 4.5m, 5.1m, new(waveSpringForm, 3.6, 34.4993478138, 2319.27415924));
        yield return new(waveSpring, 24m, 24.5m, 38.5m, 5m, 6.5m, new(waveSpringForm, 4, 38.4994155755, 3322.14953839));
        yield return new(waveSpring, 27m, 27.5m, 43.5m, 5.5m, 6.5m, new(waveSpringForm, 4.4, 43.4994827525, 4711.62808894));
        yield return new(waveSpring, 30m, 30.5m, 48.5m, 6m, 9.5m, new(waveSpringForm, 4.8, 48.499536078, 6439.29815359));

        var springHeavy = new Family("spring_heavy", "重型弹簧垫圈", "GB/T 7244-1987", "Single coil spring lock washers Heavy GB");
        var springHeavyForm = new ToolboxForm(springHeavy.Reference, 1, 20, -1.2);
        yield return new(springHeavy, 6m, 6.68m, 11.88m, 1.8m, 4.5m, new(springHeavyForm, 0.9, 11.8800001, 131.789137236));
        yield return new(springHeavy, 8m, 8.68m, 15.08m, 2.4m, 6m, new(springHeavyForm, 1.2, 15.0800001, 276.611664848));
        yield return new(springHeavy, 10m, 10.9m, 18.5m, 3m, 7.5m, new(springHeavyForm, 1.5, 18.5000001, 508.014520063));
        yield return new(springHeavy, 12m, 12.9m, 21.5m, 3.5m, 8.75m, new(springHeavyForm, 1.75, 21.5000001, 784.914373263));
        yield return new(springHeavy, 14m, 14.9m, 24.5m, 4.1m, 10.25m, new(springHeavyForm, 2.05, 24.5000001, 1174.69825566));
        yield return new(springHeavy, 16m, 16.9m, 27.5m, 4.8m, 12m, new(springHeavyForm, 2.4, 27.5000001, 1708.84846987));
        yield return new(springHeavy, 18m, 19.04m, 30.64m, 5.3m, 13.25m, new(springHeavyForm, 2.65, 30.6400001, 2311.66730245));
        yield return new(springHeavy, 20m, 21.04m, 33.84m, 6m, 15m, new(springHeavyForm, 3, 33.8400001, 3187.04175847));
        yield return new(springHeavy, 22m, 23.34m, 37.74m, 6.6m, 16.5m, new(springHeavyForm, 3.3, 37.7400001, 4391.60614722));
        yield return new(springHeavy, 24m, 25.5m, 40.5m, 7.1m, 17.75m, new(springHeavyForm, 3.55, 40.5000001, 5318.51863339));
        yield return new(springHeavy, 27m, 28.5m, 45.5m, 8m, 20m, new(springHeavyForm, 4, 45.4998986649, 7613.61940079));
        yield return new(springHeavy, 30m, 31.5m, 50.1m, 9m, 22.5m, new(springHeavyForm, 4.5, 50.0988878648, 10326.0037725));
        yield return new(springHeavy, 33m, 34.7m, 55.1m, 9.9m, 24.75m, new(springHeavyForm, 4.95, 55.0972767567, 13710.0287075));
        yield return new(springHeavy, 36m, 37.7m, 59.7m, 10.8m, 27m, new(springHeavyForm, 5.4, 59.6951393468, 17490.6116466));
    }
}
