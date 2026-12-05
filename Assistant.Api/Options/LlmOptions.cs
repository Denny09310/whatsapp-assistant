using System.ComponentModel.DataAnnotations;

namespace Assistant.Api.Options;

public sealed class LlmOptions
{
    public const string SectionName = "Llm";

    [Required]
    public string Endpoint { get; set; } = "http://llama.cpp:8080/v1";

    [Required]
    public string Model { get; set; } = "LFM3-OMNI";

    [Required]
    public string ApiKey { get; set; } = "not-required";
}
