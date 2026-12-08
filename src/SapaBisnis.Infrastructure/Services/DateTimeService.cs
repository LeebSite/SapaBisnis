using SapaBisnis.Application.Common.Interfaces;

namespace SapaBisnis.Infrastructure.Services;

public class DateTimeService : IDateTimeService
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
