// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

#nullable enable

using System;
using System.Text.Json;
using Azure.DataApiBuilder.Config.Converters;
using Azure.DataApiBuilder.Config.ObjectModel.Embeddings;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Azure.DataApiBuilder.Service.Tests.UnitTests;

/// <summary>
/// Unit tests for EmbeddingsOptionsConverterFactory — deserialization, serialization,
/// required field validation, and known gaps (chunking, API key exposure).
/// </summary>
[TestClass]
public class EmbeddingsOptionsConverterFactoryTests
{
    private static JsonSerializerOptions CreateSerializerOptions()
    {
        JsonSerializerOptions options = new()
        {
            PropertyNameCaseInsensitive = true
        };
        options.Converters.Add(new EmbeddingsOptionsConverterFactory());
        return options;
    }

    #region Read — Happy Path

    [TestMethod]
    public void Read_FullAzureOpenAIConfig_DeserializesAllProperties()
    {
        string json = @"{
            ""enabled"": true,
            ""provider"": ""azure-openai"",
            ""base-url"": ""https://my-openai.openai.azure.com"",
            ""api-key"": ""test-key"",
            ""model"": ""text-embedding-ada-002"",
            ""api-version"": ""2024-06-01"",
            ""dimensions"": 256,
            ""timeout-ms"": 15000,
            ""endpoint"": {
                ""enabled"": true,
                ""roles"": [""admin"", ""reader""]
            },
            ""health"": {
                ""enabled"": true,
                ""threshold-ms"": 3000,
                ""test-text"": ""ping"",
                ""expected-dimensions"": 256
            }
        }";

        EmbeddingsOptions? result = JsonSerializer.Deserialize<EmbeddingsOptions>(json, CreateSerializerOptions());

        Assert.IsNotNull(result);
        Assert.IsTrue(result.Enabled);
        Assert.AreEqual(EmbeddingProviderType.AzureOpenAI, result.Provider);
        Assert.AreEqual("https://my-openai.openai.azure.com", result.BaseUrl);
        Assert.AreEqual("test-key", result.ApiKey);
        Assert.AreEqual("text-embedding-ada-002", result.Model);
        Assert.AreEqual("2024-06-01", result.ApiVersion);
        Assert.AreEqual(256, result.Dimensions);
        Assert.AreEqual(15000, result.TimeoutMs);

        Assert.IsNotNull(result.Endpoint);
        Assert.IsTrue(result.Endpoint.Enabled);
        Assert.IsNotNull(result.Endpoint.Roles);
        Assert.AreEqual(2, result.Endpoint.Roles.Length);

        Assert.IsNotNull(result.Health);
        Assert.IsTrue(result.Health.Enabled);
        Assert.AreEqual(3000, result.Health.ThresholdMs);
        Assert.AreEqual("ping", result.Health.TestText);
        Assert.AreEqual(256, result.Health.ExpectedDimensions);
    }

    [TestMethod]
    public void Read_MinimalOpenAIConfig_DeserializesWithDefaults()
    {
        string json = @"{
            ""provider"": ""openai"",
            ""base-url"": ""https://api.openai.com"",
            ""api-key"": ""sk-test""
        }";

        EmbeddingsOptions? result = JsonSerializer.Deserialize<EmbeddingsOptions>(json, CreateSerializerOptions());

        Assert.IsNotNull(result);
        Assert.AreEqual(EmbeddingProviderType.OpenAI, result.Provider);
        Assert.IsTrue(result.Enabled); // default
        Assert.IsNull(result.Model);
        Assert.AreEqual("text-embedding-3-small", result.EffectiveModel); // OpenAI default
        Assert.AreEqual(30000, result.EffectiveTimeoutMs); // default
        Assert.IsNull(result.Endpoint);
        Assert.IsNull(result.Health);
    }

    [TestMethod]
    public void Read_PropertyNames_AreCaseInsensitive()
    {
        string json = @"{
            ""Provider"": ""openai"",
            ""Base-URL"": ""https://api.openai.com"",
            ""API-KEY"": ""sk-test""
        }";

        // The converter lowercases property names, so mixed case should still work
        EmbeddingsOptions? result = JsonSerializer.Deserialize<EmbeddingsOptions>(json, CreateSerializerOptions());
        Assert.IsNotNull(result);
        Assert.AreEqual("https://api.openai.com", result.BaseUrl);
    }

    [TestMethod]
    public void Read_UnknownProperties_AreSkipped()
    {
        string json = @"{
            ""provider"": ""openai"",
            ""base-url"": ""https://api.openai.com"",
            ""api-key"": ""sk-test"",
            ""unknown-property"": ""should be ignored"",
            ""another-unknown"": 42
        }";

        EmbeddingsOptions? result = JsonSerializer.Deserialize<EmbeddingsOptions>(json, CreateSerializerOptions());
        Assert.IsNotNull(result);
        Assert.AreEqual(EmbeddingProviderType.OpenAI, result.Provider);
    }

    #endregion

    #region Read — Required Field Validation

    [TestMethod]
    [ExpectedException(typeof(JsonException))]
    public void Read_MissingProvider_ThrowsJsonException()
    {
        string json = @"{
            ""base-url"": ""https://api.openai.com"",
            ""api-key"": ""sk-test""
        }";

        JsonSerializer.Deserialize<EmbeddingsOptions>(json, CreateSerializerOptions());
    }

    [TestMethod]
    [ExpectedException(typeof(JsonException))]
    public void Read_MissingBaseUrl_ThrowsJsonException()
    {
        string json = @"{
            ""provider"": ""openai"",
            ""api-key"": ""sk-test""
        }";

        JsonSerializer.Deserialize<EmbeddingsOptions>(json, CreateSerializerOptions());
    }

    [TestMethod]
    [ExpectedException(typeof(JsonException))]
    public void Read_MissingApiKey_ThrowsJsonException()
    {
        string json = @"{
            ""provider"": ""openai"",
            ""base-url"": ""https://api.openai.com""
        }";

        JsonSerializer.Deserialize<EmbeddingsOptions>(json, CreateSerializerOptions());
    }

    [TestMethod]
    [ExpectedException(typeof(JsonException))]
    public void Read_InvalidProviderValue_ThrowsJsonException()
    {
        string json = @"{
            ""provider"": ""google-ai"",
            ""base-url"": ""https://api.example.com"",
            ""api-key"": ""test-key""
        }";

        JsonSerializer.Deserialize<EmbeddingsOptions>(json, CreateSerializerOptions());
    }

    #endregion

    #region Read — Chunking Deserialization Gap (Bug B6)

    [TestMethod]
    [Description("Verifies that the converter correctly deserializes the chunking section — Bug B6 fixed.")]
    public void Read_ChunkingSection_IsDeserialized()
    {
        string json = @"{
            ""provider"": ""openai"",
            ""base-url"": ""https://api.openai.com"",
            ""api-key"": ""sk-test"",
            ""chunking"": {
                ""enabled"": true,
                ""size-chars"": 500,
                ""overlap-chars"": 100
            }
        }";

        EmbeddingsOptions? result = JsonSerializer.Deserialize<EmbeddingsOptions>(json, CreateSerializerOptions());

        Assert.IsNotNull(result);
        Assert.IsNotNull(result.Chunking, "Chunking should be deserialized (Bug B6 fixed).");
        Assert.IsTrue(result.Chunking.Enabled);
        Assert.AreEqual(500, result.Chunking.SizeChars);
        Assert.AreEqual(100, result.Chunking.OverlapChars);
    }

    #endregion

    #region Write — Serialization

    [TestMethod]
    public void Write_SerializesAllProperties()
    {
        EmbeddingsOptions options = new(
            Provider: EmbeddingProviderType.AzureOpenAI,
            BaseUrl: "https://my-openai.openai.azure.com",
            ApiKey: "test-key",
            Model: "ada-002",
            ApiVersion: "2024-06-01",
            Dimensions: 256,
            TimeoutMs: 15000);

        string json = JsonSerializer.Serialize(options, CreateSerializerOptions());
        JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        Assert.AreEqual("azure-openai", root.GetProperty("provider").GetString());
        Assert.AreEqual("https://my-openai.openai.azure.com", root.GetProperty("base-url").GetString());
        Assert.AreEqual("ada-002", root.GetProperty("model").GetString());
        Assert.AreEqual("2024-06-01", root.GetProperty("api-version").GetString());
        Assert.AreEqual(256, root.GetProperty("dimensions").GetInt32());
        Assert.AreEqual(15000, root.GetProperty("timeout-ms").GetInt32());
    }

    [TestMethod]
    [Description("Documents that the Write method exposes the API key in plaintext — known issue (Bug B3).")]
    public void Write_ApiKey_ExposedInPlaintext()
    {
        string secretKey = "sk-super-secret-key-12345";
        EmbeddingsOptions options = new(
            Provider: EmbeddingProviderType.OpenAI,
            BaseUrl: "https://api.openai.com",
            ApiKey: secretKey);

        string json = JsonSerializer.Serialize(options, CreateSerializerOptions());

        // BUG: API key is written in plaintext. This should be masked or replaced with @env() reference.
        Assert.IsTrue(json.Contains(secretKey),
            "Expected API key to be in plaintext in serialized output (Bug B3). " +
            "If this fails, the bug has been fixed — update this test.");
    }

    [TestMethod]
    public void Write_OmitsOptionalProperties_WhenNull()
    {
        EmbeddingsOptions options = new(
            Provider: EmbeddingProviderType.OpenAI,
            BaseUrl: "https://api.openai.com",
            ApiKey: "test-key");

        string json = JsonSerializer.Serialize(options, CreateSerializerOptions());

        // These optional properties should not be serialized when not provided
        Assert.IsFalse(json.Contains("\"model\""), "model should not be serialized when null");
        Assert.IsFalse(json.Contains("\"api-version\""), "api-version should not be serialized when null");
        Assert.IsFalse(json.Contains("\"timeout-ms\""), "timeout-ms should not be serialized when null");
        // Note: dimensions, endpoint, health, chunking, cache may appear with defaults
    }

    [TestMethod]
    public void Write_RoundTrip_PreservesValues()
    {
        EmbeddingsOptions original = new(
            Provider: EmbeddingProviderType.AzureOpenAI,
            BaseUrl: "https://my-openai.openai.azure.com",
            ApiKey: "test-key",
            Model: "ada-002",
            Dimensions: 1536,
            Endpoint: new EmbeddingsEndpointOptions(enabled: true, roles: new[] { "admin" }),
            Health: new EmbeddingsHealthCheckConfig(enabled: true, thresholdMs: 3000));

        JsonSerializerOptions serializerOptions = CreateSerializerOptions();
        string json = JsonSerializer.Serialize(original, serializerOptions);
        EmbeddingsOptions? deserialized = JsonSerializer.Deserialize<EmbeddingsOptions>(json, serializerOptions);

        Assert.IsNotNull(deserialized);
        Assert.AreEqual(original.Provider, deserialized.Provider);
        Assert.AreEqual(original.BaseUrl, deserialized.BaseUrl);
        Assert.AreEqual(original.ApiKey, deserialized.ApiKey);
        Assert.AreEqual(original.Model, deserialized.Model);
        Assert.AreEqual(original.Dimensions, deserialized.Dimensions);
        Assert.IsNotNull(deserialized.Endpoint);
        Assert.IsTrue(deserialized.Endpoint.Enabled);
        Assert.IsNotNull(deserialized.Health);
        Assert.IsTrue(deserialized.Health.Enabled);
    }

    #endregion

    #region CanConvert Tests

    [TestMethod]
    public void CanConvert_EmbeddingsOptions_ReturnsTrue()
    {
        EmbeddingsOptionsConverterFactory factory = new();
        Assert.IsTrue(factory.CanConvert(typeof(EmbeddingsOptions)));
    }

    [TestMethod]
    public void CanConvert_OtherType_ReturnsFalse()
    {
        EmbeddingsOptionsConverterFactory factory = new();
        Assert.IsFalse(factory.CanConvert(typeof(string)));
        Assert.IsFalse(factory.CanConvert(typeof(int)));
    }

    #endregion
}
