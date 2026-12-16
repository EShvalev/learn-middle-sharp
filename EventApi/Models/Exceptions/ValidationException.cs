namespace EventApi.Models.Exceptions
{
    public sealed class ValidationException : Exception
    {
        public IDictionary<string, ICollection<string>> Errors { get; } = new Dictionary<string, ICollection<string>>();

        public ValidationException(IDictionary<string, ICollection<string>> errors) : base("Ошибка валидации")
        {
            Errors = errors;
        }

        public ValidationException(string field, string error) : base("Ошибка валидации")
        {
            Errors = new Dictionary<string, ICollection<string>>
            {
                { field, new[] { error } }
            };
        }
    }

    public sealed class ValidationErrors
    {
        private readonly Dictionary<string, ICollection<string>> _errors = new();

        public void Add(string field, string message)
        {
            if (!_errors.TryGetValue(field, out var list))
            {
                list = [];
                _errors[field] = list;
            }
            list.Add(message);
        }

        public void ThrowIfAny()
        {
            if (_errors.Count > 0)
                throw new ValidationException(_errors);
        }
    }
}
