using System.Collections.ObjectModel;

namespace SecsGem.NetCore.Feature.Server
{
    /// <summary>
    /// List that throws when an id is already used, lists that share an id space share the dictionary
    /// </summary>
    public sealed class UniqueList<T> : Collection<T> where T : class
    {
        private readonly Func<T, SecsId> _getId;

        private readonly Dictionary<SecsId, object> _used;

        internal UniqueList(Func<T, SecsId> getId, Dictionary<SecsId, object> used = null)
        {
            _getId = getId;
            _used = used ?? new();
        }

        /// <exception cref="ArgumentException">An id is missing or already used, the items before it are added</exception>
        public void AddRange(IEnumerable<T> items)
        {
            foreach (var item in items.ToList()) Add(item);
        }

        protected override void InsertItem(int index, T item)
        {
            Register(item);
            base.InsertItem(index, item);
        }

        protected override void SetItem(int index, T item)
        {
            var old = this[index];
            _used.Remove(_getId(old));
            try
            {
                Register(item);
            }
            catch
            {
                _used.Add(_getId(old), old);
                throw;
            }
            base.SetItem(index, item);
        }

        protected override void RemoveItem(int index)
        {
            _used.Remove(_getId(this[index]));
            base.RemoveItem(index);
        }

        protected override void ClearItems()
        {
            foreach (var item in this) _used.Remove(_getId(item));
            base.ClearItems();
        }

        private void Register(T item)
        {
            ArgumentNullException.ThrowIfNull(item);
            var id = _getId(item);
            if (id.IsEmpty) throw new ArgumentException($"{typeof(T).Name} has no id");
            if (_used.TryGetValue(id, out var other)) throw new ArgumentException($"{typeof(T).Name} id {id} is already used by a {other.GetType().Name}");
            _used.Add(id, item);
        }
    }
}
