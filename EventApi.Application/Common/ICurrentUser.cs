namespace EventApi.Application.Common
{
    public interface ICurrentUser
    {
        public Guid? UserId { get; }
        public Guid GetRequiredUserId();
        public bool IsAuthenticated { get; }
        public bool IsAdmin { get; }
        public bool IsInRole(string role);
    }
}
