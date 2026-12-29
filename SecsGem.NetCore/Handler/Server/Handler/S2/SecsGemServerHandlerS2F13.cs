using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
	[SecsGemStream(2, 13)]
	[SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
	public class SecsGemServerHandlerS2F13 : SecsGemServerStreamHandler
	{
		public override async Task Execute()
		{
			IEnumerable<IEquipmentConstant> items;
			if (Context.Message.Root.Count == 0)
			{
				items = Context.Kernel.Feature.EquipmentConstants;
			}
			else
			{
				items = Context.Message.Root.Items.Select(x =>
						Context.Kernel.Feature.EquipmentConstants.FirstOrDefault(y => y.Id == x.ToId())
				).ToList();
			}

			await Context.ReplyAsync(L(
					items.Select(x => x == null ? L() : x.Value.IsEmpty ? A("") : x.Value).ToArray()
			));
		}
	}
}
