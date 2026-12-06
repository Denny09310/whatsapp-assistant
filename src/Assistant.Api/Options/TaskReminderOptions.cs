using System.ComponentModel.DataAnnotations;

namespace Assistant.Api.Options;

/// <summary>Configuration for durable tasks and scheduled WhatsApp reminders.</summary>
public sealed class TaskReminderOptions
{
    /// <summary>The configuration section containing these settings.</summary>
    public const string SectionName = "TaskReminder";

    /// <summary>The Valkey/Redis connection string.</summary>
    [Required]
    public string RedisConnectionString { get; set; } =
        "valkey:6379,abortConnect=false";

    /// <summary>The time zone used to interpret local reminder times.</summary>
    [Required]
    public string TimeZoneId { get; set; } = "UTC";
}
