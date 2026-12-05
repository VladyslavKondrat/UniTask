using System.Reflection;
using NetArchTest.Rules;
using UniTask.SharedKernel;

namespace UniTask.Architecture.Tests;

public sealed class CleanArchitectureGuardTests
{
    private static readonly string[] DomainAssemblyNames =
    [
        "UniTask.ApplicationFulfillment.Domain",
        "UniTask.TaskManagement.Domain",
        "UniTask.UserIdentity.Domain"
    ];

    [Fact]
    public void Check_DomainAssemblies_InfrastructureReferences_ShouldBeAbsent()
    {
        foreach (var assemblyName in DomainAssemblyNames)
        {
            var assembly = Assembly.Load(assemblyName);

            Assert.True(
                Types.InAssembly(assembly)
                    .Should()
                    .NotHaveDependencyOn("Microsoft.EntityFrameworkCore")
                    .GetResult()
                    .IsSuccessful,
                $"{assemblyName} must not depend on Entity Framework Core.");

            Assert.True(
                Types.InAssembly(assembly)
                    .Should()
                    .NotHaveDependencyOn("Microsoft.AspNetCore")
                    .GetResult()
                    .IsSuccessful,
                $"{assemblyName} must not depend on ASP.NET Core.");
        }
    }

    [Fact]
    public void Check_DomainAssemblies_PublicSetters_ShouldBeAbsent()
    {
        foreach (var assemblyName in DomainAssemblyNames)
        {
            var assembly = Assembly.Load(assemblyName);
            var publicSetters = assembly.GetTypes()
                .SelectMany(type => type.GetProperties(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                .Where(property =>
                    property.SetMethod?.IsPublic == true &&
                    !property.SetMethod.ReturnParameter.GetRequiredCustomModifiers()
                        .Contains(typeof(System.Runtime.CompilerServices.IsExternalInit)))
                .Select(property => property.Name)
                .ToArray();

            Assert.Empty(publicSetters);
        }
    }

    [Fact]
    public void Check_DomainAssemblies_CrossContextReferences_ShouldBeAbsent()
    {
        foreach (var assemblyName in DomainAssemblyNames)
        {
            var assembly = Assembly.Load(assemblyName);
            var forbiddenReferences = new HashSet<string>(
                DomainAssemblyNames.Where(name => name != assemblyName));
            var referencedContextAssemblies = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .Where(name => name is not null && forbiddenReferences.Contains(name))
                .ToArray();

            Assert.Empty(referencedContextAssemblies);
        }
    }

    [Fact]
    public void Check_DomainAssemblies_SharedKernelReference_ShouldBeAllowed()
    {
        var sharedKernelName = typeof(Money).Assembly.GetName().Name;

        foreach (var assemblyName in DomainAssemblyNames)
        {
            var assembly = Assembly.Load(assemblyName);
            var referencesSharedKernel = assembly.GetReferencedAssemblies()
                .Any(reference => reference.Name == sharedKernelName);

            Assert.True(
                assemblyName is "UniTask.ApplicationFulfillment.Domain" or "UniTask.TaskManagement.Domain"
                    ? referencesSharedKernel
                    : !referencesSharedKernel,
                $"{assemblyName} has an unexpected Shared Kernel dependency.");
        }
    }

    [Fact]
    public void Check_Infrastructure_ImplementationTypes_ShouldBeInternalAndSealed()
    {
        var assemblyNames = new[]
        {
            "UniTask.ApplicationFulfillment.Infrastructure",
            "UniTask.TaskManagement.Infrastructure",
            "UniTask.UserIdentity.Infrastructure"
        };

        foreach (var assemblyName in assemblyNames)
        {
            var implementationTypes = Assembly.Load(assemblyName)
                .GetTypes()
                .Where(type =>
                    type.IsClass &&
                    !type.IsNested &&
                    !type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false) &&
                    type.Name != "DependencyInjection" &&
                    type.Namespace?.Contains(".Migrations", StringComparison.Ordinal) != true)
                .ToArray();

            Assert.All(implementationTypes, type =>
            {
                Assert.True(type.IsNotPublic, $"{type.FullName} must be internal.");
                Assert.True(type.IsSealed, $"{type.FullName} must be sealed.");
            });
        }
    }

    [Fact]
    public void Check_SharedKernel_PublicTypes_ShouldBeImmutableValueObjects()
    {
        var allowedTypes = new[]
        {
            typeof(Money),
            typeof(Currency),
            typeof(Description)
        };
        var publicTypes = typeof(Money).Assembly.GetExportedTypes();

        Assert.Equal(allowedTypes.OrderBy(type => type.FullName), publicTypes.OrderBy(type => type.FullName));
    }
}
