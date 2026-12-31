using SecsGem.NetCore.Handler;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler
{
    [SecsGemStream(2, 15)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    [SecsGemLane(SecsGemLane.Constants)]
    public class SecsGemServerHandlerS2F15 : SecsGemServerStreamHandler
    {
        public override SecsValue? Busy => B((byte)SecsAck.EAC.Busy);

        public override async Task Execute()
        {
            var values = Context.Message.Root.Items.Select(x => (Id: x[0].ToId(), Value: x[1])).ToList();
            await Context.ReplyAsync(B((byte)await Apply(values)));
        }

        private async Task<SecsAck.EAC> Apply(List<(SecsId Id, SecsValue Value)> values)
        {
            var feature = Context.Kernel.Feature;
            var current = feature.Current;
            List<EquipmentConstant> constants = new();
            foreach (var (id, value) in values)
            {
                var ec = current.EquipmentConstants.FirstOrDefault(x => x.Id == id);
                if (ec == null) return SecsAck.EAC.OneOrMoreConstantDoNotExist;
                if (constants.Any(x => x.Id == id)) return SecsAck.EAC.OneOrMoreValueOutOfRange;
                if (!ec.IsValid(value, out var converted)) return SecsAck.EAC.OneOrMoreValueOutOfRange;
                constants.Add(ec.CopyWith(converted));
            }

            List<EquipmentConstant> Copies() => constants.Select(y => y.CopyWith(y.Value)).ToList();
            var kernel = Context.Kernel;

            // Nothing to undo if it is refused, nothing changed yet
            var result = await kernel.CallAsync(x => x.ValidateConstants(Copies()), SecsAck.EAC.Busy);
            if (result != SecsAck.EAC.Ok) return result;

            try
            {
                feature.Edit(f => f.SetConstants(constants));
            }
            catch (SecsGemException ex)
            {
                // Not stored, so not used: the machine never saw them
                await kernel.ReportAsync(ex);
                return SecsAck.EAC.Busy;
            }

            // Validated, so a throw is a bug of the equipment: only reported, the values stay
            await kernel.NotifyAsync(x => x.ApplyConstants(Copies()));
            return SecsAck.EAC.Ok;
        }
    }
}
