using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 15)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    [SecsGemLane(SecsGemLane.Constants)]
    public class SecsGemServerHandlerS2F15 : SecsGemServerStreamHandler
    {
        public override Item Busy => B((byte)SECS_RESPONSE.EAC.Busy);

        public override async Task Execute()
        {
            var values = Context.Message.SecsItem.Items.Select(x => (Id: x[0].ToId(), Value: x[1].ToSecsValue())).ToList();
            await Context.ReplyAsync(B((byte)await Apply(values)));
        }

        private async Task<SECS_RESPONSE.EAC> Apply(List<(SecsId Id, SecsValue Value)> values)
        {
            var feature = Context.Kernel.Feature;
            var current = feature.Current;
            List<EquipmentConstant> constants = new();
            foreach (var (id, value) in values)
            {
                var ec = current.EquipmentConstants.FirstOrDefault(x => x.Id == id);
                if (ec == null) return SECS_RESPONSE.EAC.OneOrMoreConstantDoNotExist;
                if (!ec.IsValid(value, out var converted)) return SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange;
                constants.Add(ec.CopyWith(converted));
            }

            List<EquipmentConstant> Copies() => constants.Select(y => y.CopyWith(y.Value)).ToList();
            var kernel = Context.Kernel;

            // Nothing to undo if it is refused, nothing changed yet
            var result = await kernel.CallAsync(x => x.ValidateConstants(Copies()), SECS_RESPONSE.EAC.Busy);
            if (result != SECS_RESPONSE.EAC.Ok) return result;

            try
            {
                feature.Edit(f => f.SetConstants(constants));
            }
            catch (SecsGemException ex)
            {
                // Not stored, so not used: the machine never saw them
                await kernel.ReportAsync(ex);
                return SECS_RESPONSE.EAC.Busy;
            }

            // Validated, so a throw is a bug of the equipment: only reported, the values stay
            await kernel.NotifyAsync(x => x.ApplyConstants(Copies()));
            return SECS_RESPONSE.EAC.Ok;
        }
    }
}
