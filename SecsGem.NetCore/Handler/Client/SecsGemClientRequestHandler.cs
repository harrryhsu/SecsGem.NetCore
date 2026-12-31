using SecsGem.NetCore.Handler;

namespace SecsGem.NetCore.Handler
{
    public class SecsGemClientRequestHandler : SecsGemRequestHandler<SecsGemClient, ISecsGemHost>
    {
        public SecsGemClientRequestHandler(SecsGemClient kernel) : base(kernel)
        { }
    }
}
