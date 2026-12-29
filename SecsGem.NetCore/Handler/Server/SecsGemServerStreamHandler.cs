namespace SecsGem.NetCore.Handler
{
    public abstract class SecsGemServerStreamHandler : SecsGemStreamHandler<SecsGemServer>
    {
        /// <summary>
        /// Change the features of the equipment, for a message that changes them. Only handlers can, the rest of the code changes them through Function,
        /// which also tells the host. Works on a copy that replaces the current one when the callback returns, so everyone sees all of the changes at once,
        /// or none if it throws. What the host set up (reports, links, enabled events and alarms, constants) is stored before the change is used.
        /// Other edits wait meanwhile, so do nothing slow inside.
        /// </summary>
        /// <exception cref="InvalidOperationException">Called inside of another Edit</exception>
        /// <exception cref="SecsGemException">The host settings could not be stored, nothing changed</exception>
        protected void Edit(Action<SecsGemServerFeature> change) => Context.Kernel.Feature.Edit(change);

        /// <inheritdoc cref="Edit(Action{SecsGemServerFeature})"/>
        /// <returns>What the callback returns</returns>
        protected T Edit<T>(Func<SecsGemServerFeature, T> change) => Context.Kernel.Feature.Edit(change);

        // Only make Edit(async ...) a compile error, it would commit at the first await

        [Obsolete("Edit can not wait for something, do that first and call Edit with the result", true)]
        protected void Edit(Func<SecsGemServerFeature, Task> change) => throw new NotSupportedException();

        [Obsolete("Edit can not wait for something, do that first and call Edit with the result", true)]
        protected void Edit<T>(Func<SecsGemServerFeature, Task<T>> change) => throw new NotSupportedException();
    }
}
