// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using Azure.DataApiBuilder.Config.ObjectModel.Embeddings;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Azure.DataApiBuilder.Service.Tests.UnitTests;

/// <summary>
/// Unit tests for EmbeddingsEndpointOptions — role resolution, access control, and defaults.
/// </summary>
[TestClass]
public class EmbeddingsEndpointOptionsTests
{
    #region Constructor Tests

    [TestMethod]
    public void DefaultConstructor_SetsDisabledByDefault()
    {
        EmbeddingsEndpointOptions options = new();
        Assert.IsFalse(options.Enabled);
        Assert.IsNull(options.Roles);
        Assert.IsFalse(options.UserProvidedEnabled);
    }

    [TestMethod]
    public void Constructor_WithEnabled_SetsUserProvidedFlag()
    {
        EmbeddingsEndpointOptions options = new(enabled: true);
        Assert.IsTrue(options.Enabled);
        Assert.IsTrue(options.UserProvidedEnabled);
    }

    [TestMethod]
    public void Constructor_WithRoles_SetsValues()
    {
        string[] roles = new[] { "admin", "reader" };
        EmbeddingsEndpointOptions options = new(enabled: true, roles: roles);
        Assert.IsNotNull(options.Roles);
        Assert.AreEqual(2, options.Roles.Length);
    }

    [TestMethod]
    public void Constructor_WithNullEnabled_DefaultsToFalse()
    {
        EmbeddingsEndpointOptions options = new(enabled: null);
        Assert.IsFalse(options.Enabled);
        Assert.IsFalse(options.UserProvidedEnabled);
    }

    #endregion

    #region GetEffectiveRoles Tests

    [TestMethod]
    public void GetEffectiveRoles_DevMode_NoRoles_ReturnsAnonymous()
    {
        EmbeddingsEndpointOptions options = new(enabled: true);
        string[] roles = options.GetEffectiveRoles(isDevelopmentMode: true);
        Assert.AreEqual(1, roles.Length);
        Assert.AreEqual(EmbeddingsEndpointOptions.ANONYMOUS_ROLE, roles[0]);
    }

    [TestMethod]
    public void GetEffectiveRoles_ProdMode_NoRoles_ReturnsAuthenticated()
    {
        EmbeddingsEndpointOptions options = new(enabled: true);
        string[] roles = options.GetEffectiveRoles(isDevelopmentMode: false);
        Assert.AreEqual(1, roles.Length);
        Assert.AreEqual("authenticated", roles[0]);
    }

    [TestMethod]
    public void GetEffectiveRoles_WithConfiguredRoles_ReturnsThem_RegardlessOfMode()
    {
        string[] configuredRoles = new[] { "admin", "editor" };
        EmbeddingsEndpointOptions options = new(enabled: true, roles: configuredRoles);

        string[] devRoles = options.GetEffectiveRoles(isDevelopmentMode: true);
        string[] prodRoles = options.GetEffectiveRoles(isDevelopmentMode: false);

        CollectionAssert.AreEqual(configuredRoles, devRoles);
        CollectionAssert.AreEqual(configuredRoles, prodRoles);
    }

    [TestMethod]
    public void GetEffectiveRoles_EmptyRolesArray_TreatedAsNoRoles()
    {
        EmbeddingsEndpointOptions options = new(enabled: true, roles: Array.Empty<string>());

        // Empty array should be treated same as no roles — falls back to defaults
        string[] devRoles = options.GetEffectiveRoles(isDevelopmentMode: true);
        Assert.AreEqual(1, devRoles.Length);
        Assert.AreEqual(EmbeddingsEndpointOptions.ANONYMOUS_ROLE, devRoles[0]);

        string[] prodRoles = options.GetEffectiveRoles(isDevelopmentMode: false);
        Assert.AreEqual(1, prodRoles.Length);
        Assert.AreEqual("authenticated", prodRoles[0]);
    }

    #endregion

    #region IsRoleAllowed Tests

    [TestMethod]
    public void IsRoleAllowed_DevMode_Anonymous_Allowed()
    {
        EmbeddingsEndpointOptions options = new(enabled: true);
        Assert.IsTrue(options.IsRoleAllowed("anonymous", isDevelopmentMode: true));
    }

    [TestMethod]
    public void IsRoleAllowed_ProdMode_Anonymous_DeniedByDefault()
    {
        EmbeddingsEndpointOptions options = new(enabled: true);
        Assert.IsFalse(options.IsRoleAllowed("anonymous", isDevelopmentMode: false));
    }

    [TestMethod]
    public void IsRoleAllowed_CaseInsensitive()
    {
        EmbeddingsEndpointOptions options = new(enabled: true, roles: new[] { "Admin" });
        Assert.IsTrue(options.IsRoleAllowed("admin", isDevelopmentMode: false));
        Assert.IsTrue(options.IsRoleAllowed("ADMIN", isDevelopmentMode: false));
        Assert.IsTrue(options.IsRoleAllowed("Admin", isDevelopmentMode: false));
    }

    [TestMethod]
    public void IsRoleAllowed_WrongRole_Denied()
    {
        EmbeddingsEndpointOptions options = new(enabled: true, roles: new[] { "admin" });
        Assert.IsFalse(options.IsRoleAllowed("reader", isDevelopmentMode: false));
    }

    [TestMethod]
    public void IsRoleAllowed_MultipleRoles_AllAllowed()
    {
        EmbeddingsEndpointOptions options = new(enabled: true, roles: new[] { "admin", "editor", "viewer" });
        Assert.IsTrue(options.IsRoleAllowed("admin", isDevelopmentMode: false));
        Assert.IsTrue(options.IsRoleAllowed("editor", isDevelopmentMode: false));
        Assert.IsTrue(options.IsRoleAllowed("viewer", isDevelopmentMode: false));
        Assert.IsFalse(options.IsRoleAllowed("unknown", isDevelopmentMode: false));
    }

    [TestMethod]
    public void IsRoleAllowed_DevMode_NonAnonymousRoleWithNoConfig_Denied()
    {
        // Dev mode defaults to anonymous only; a non-anonymous role should be denied
        EmbeddingsEndpointOptions options = new(enabled: true);
        Assert.IsFalse(options.IsRoleAllowed("admin", isDevelopmentMode: true));
    }

    #endregion

    #region Constants Tests

    [TestMethod]
    public void DefaultPath_IsEmbed()
    {
        Assert.AreEqual("/embed", EmbeddingsEndpointOptions.DEFAULT_PATH);
    }

    [TestMethod]
    public void AnonymousRole_IsAnonymous()
    {
        Assert.AreEqual("anonymous", EmbeddingsEndpointOptions.ANONYMOUS_ROLE);
    }

    #endregion
}
