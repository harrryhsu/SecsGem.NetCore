using System.Reflection;
using System.Runtime.ExceptionServices;

namespace SecsGem.NetCore.Test.Helper
{
    /// <summary>
    /// Given to the constructor once, a test changes Target to swap the equipment or the host
    /// </summary>
    public class Proxy<T> : DispatchProxy where T : class
    {
        public T Target { get; set; }

        public T Self => (T)(object)this;

        public static Proxy<T> Create(T target)
        {
            var proxy = (Proxy<T>)(object)Create<T, Proxy<T>>();
            proxy.Target = target;
            return proxy;
        }

        protected override object Invoke(MethodInfo method, object[] args)
        {
            try
            {
                return method.Invoke(Target, args);
            }
            catch (TargetInvocationException ex)
            {
                ExceptionDispatchInfo.Throw(ex.InnerException);
                throw;
            }
        }
    }
}
