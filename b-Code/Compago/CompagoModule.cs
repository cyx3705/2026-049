using HistoryVulcan.Core.Modules;

namespace Compago;

/// <summary>Compago 的宿主装载入口。</summary>
public sealed class CompagoModule : IModuleContextAware
{
    public void Attach(IModuleContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        CompagoPage.Entry[] catalog =
        [
            new("螺母", "紧固件", FastenerNutCommand.Create(context)),
            new("螺钉", "紧固件", FastenerScrewCommand.Create(context)),
            new("垫圈", "紧固件", FastenerWasherCommand.Create(context)),
            new("键", "紧固件", FastenerKeyCommand.Create(context)),
            new("销", "紧固件", FastenerPinCommand.Create(context)),
            new("铝型材", "型材", ProfileAluminumCommand.Create(context)),
            new("角码", "型材", ProfileBracketCommand.Create(context)),
            new("T 型螺母", "型材", ProfileTNutCommand.Create(context)),
            new("地脚", "型材", ProfileLevelingFootCommand.Create(context)),
            new("机台", "型材", ProfileMachineFrameCommand.Create(context)),
            new("三视图和等轴测", "渲染", RenderViewsCommand.Create(context), "PNG 合图及四张单图"),
            new("往复运动密封圈", "密封件", SealGenerateCommand.Create(context)),
            new("O 型圈", "密封件", SealORingCommand.Create(context)),
            new("挡圈", "紧固件", FastenerRingCommand.Create(context)),
            new("梯形丝杆", "传动件", TransmissionLeadScrewCommand.Create(context)),
            new("梯形丝杆螺母", "传动件", TransmissionLeadScrewNutCommand.Create(context)),
            new("链轮", "传动件", TransmissionSprocketCommand.Create(context)),
            new("链条", "传动件", TransmissionChainCommand.Create(context)),
            new("带轮", "传动件", TransmissionPulleyCommand.Create(context)),
            new("传动带", "传动件", TransmissionBeltCommand.Create(context)),
            new("同步轮", "传动件", TransmissionTimingPulleyCommand.Create(context)),
            new("同步带", "传动件", TransmissionTimingBeltCommand.Create(context)),
            new("联轴器", "传动件", TransmissionCouplingCommand.Create(context)),
            new("齿轮", "传动件", TransmissionGearCommand.Create(context)),
            new("轴承", "传动件", BearingGenerateCommand.Create(context)),
            new("轴承座", "传动件", SupportTwinBearingCommand.Create(context)),
            new("轴", "传动件", TransmissionShaftCommand.Create(context)),
        ];

        context.RegisterCommands(registrar =>
        {
            foreach (var entry in catalog)
                registrar.Register(entry.Command);

            registrar.Register(ExportReadCommand.Create(context.Environment));
            registrar.Register(UiDescribeCommand.Create(catalog));
            registrar.Register(UiActionsCommand.Create());
            registrar.Register(UiDataCommand.Create(catalog));
        });
    }
}
