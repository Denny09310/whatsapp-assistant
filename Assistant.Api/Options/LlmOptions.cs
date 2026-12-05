using System.ComponentModel.DataAnnotations;

namespace Assistant.Api.Options;

/// <summary>Configuration for the OpenAI-compatible language model endpoint.</summary>
public sealed class LlmOptions
{
    /// <summary>The configuration section containing these settings.</summary>
    public const string SectionName = "Llm";

    /// <summary>The absolute HTTP or HTTPS base URL for the model API.</summary>
    [Required]
    public string Endpoint { get; set; } = "http://llama.cpp:8080/v1";

    /// <summary>The model identifier expected by the endpoint.</summary>
    [Required]
    public string Model { get; set; } = "LFM3-OMNI";

    /// <summary>The API key, or a placeholder when the local endpoint does not require one.</summary>
    [Required]
    public string ApiKey { get; set; } = "not-required";

    /// <summary>The maximum number of model/tool roundtrips for one chat request.</summary>
    [Range(1, 10)]
    public int MaxToolIterations { get; set; } = 4;

    /// <summary>The maximum total number of characters returned by tools in one chat request.</summary>
    [Range(1000, 10000)]
    public int MaxToolOutputCharacters { get; set; } = 6000;
}
