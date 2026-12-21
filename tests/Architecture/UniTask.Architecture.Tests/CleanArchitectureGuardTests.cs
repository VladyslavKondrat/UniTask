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

    private static readonly string[] ApplicationAssemblyNames =
    [
        "UniTask.ApplicationFulfillment.Application",
        "UniTask.TaskManagement.Application",
        "UniTask.UserIdentity.Application"
    ];

    private static readonly string[] InfrastructureAssemblyNames =
    [
        "UniTask.ApplicationFulfillment.Infrastructure",
        "UniTask.TaskManagement.Infrastructure",
        "UniTask.UserIdentity.Infrastructure"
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
    public void Check_ApplicationAssemblies_AspNetCoreReferences_ShouldBeAbsent()
    {
        foreach (var assemblyName in ApplicationAssemblyNames)
        {
            var assembly = Assembly.Load(assemblyName);

            Assert.True(
                Types.InAssembly(assembly)
                    .Should()
                    .NotHaveDependencyOn("Microsoft.AspNetCore")
                    .GetResult()
                    .IsSuccessful,
                $"{assemblyName} must not depend on ASP.NET Core.");

            var aspNetCoreReferences = assembly
                .GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .Where(name => name is not null && name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal))
                .ToArray();

            Assert.Empty(aspNetCoreReferences);
        }
    }

    [Fact]
    public void Check_DomainAssemblies_LayerAndPersistenceDependencies_ShouldBeAbsent()
    {
        var forbiddenLayerReferences = ApplicationAssemblyNames
            .Concat(InfrastructureAssemblyNames)
            .Concat(
            [
                "UniTask.ApplicationFulfillment.Presentation",
                "UniTask.TaskManagement.Presentation",
                "UniTask.UserIdentity.Presentation"
            ])
            .ToHashSet(StringComparer.Ordinal);
        var forbiddenPersistencePrefixes = new[]
        {
            "Microsoft.EntityFrameworkCore",
            "Microsoft.Data.SqlClient",
            "System.Data.SqlClient",
            "Npgsql",
            "MySqlConnector",
            "Dapper",
            "NHibernate",
            "Oracle.ManagedDataAccess"
        };

        foreach (var assemblyName in DomainAssemblyNames)
        {
            var references = Assembly.Load(assemblyName)
                .GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .Where(name => name is not null)
                .Cast<string>()
                .ToArray();

            var forbiddenReferences = references
                .Where(name =>
                    forbiddenLayerReferences.Contains(name) ||
                    forbiddenPersistencePrefixes.Any(prefix =>
                        name.StartsWith(prefix, StringComparison.Ordinal)))
                .ToArray();

            Assert.Empty(forbiddenReferences);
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
        foreach (var assemblyName in InfrastructureAssemblyNames)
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
    public void Check_DomainExceptions_InheritDomainException_ShouldBeTrue()
    {
        foreach (var assemblyName in DomainAssemblyNames)
        {
            var exceptionTypes = Assembly.Load(assemblyName)
                .GetTypes()
                .Where(type =>
                    type.Namespace?.EndsWith(".Domain.Exceptions", StringComparison.Ordinal) == true &&
                    typeof(Exception).IsAssignableFrom(type) &&
                    !(type.Name == "DomainException" && type.BaseType == typeof(Exception)));

            foreach (var exceptionType in exceptionTypes)
            {
                var baseType = exceptionType.BaseType;
                while (baseType is not null && baseType.Name != "DomainException")
                {
                    baseType = baseType.BaseType;
                }

                Assert.NotNull(baseType);
                Assert.NotSame(typeof(Exception), baseType);
            }
        }
    }

    [Fact]
    public void Check_ForeignDtoTypes_DomainAndApplicationAssemblies_ShouldBeAbsent()
    {
        foreach (var assemblyName in DomainAssemblyNames.Concat(ApplicationAssemblyNames))
        {
            var foreignDtoTypes = Assembly.Load(assemblyName)
                .GetTypes()
                .Where(type => type.Name.EndsWith("_DTO", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            Assert.Empty(foreignDtoTypes);
        }
    }

    [Fact]
    public void Check_Infrastructure_AclTypes_ShouldBeInternalAndSealed()
    {
        foreach (var assemblyName in InfrastructureAssemblyNames)
        {
            var assemblyTypes = Assembly.Load(assemblyName).GetTypes();
            var aclTypes = assemblyTypes
                .Where(type => type.Namespace?.Contains(".Acl", StringComparison.Ordinal) == true)
                .ToArray();
            var foreignDtoTypes = assemblyTypes
                .Where(type => type.Name.EndsWith("_DTO", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            Assert.All(aclTypes, type =>
            {
                Assert.True(type.IsNotPublic, $"{type.FullName} must be internal.");
                if (type.IsClass)
                {
                    Assert.True(type.IsSealed, $"{type.FullName} must be sealed.");
                }
            });

            Assert.All(foreignDtoTypes, type =>
            {
                Assert.Contains(".Acl", type.Namespace, StringComparison.Ordinal);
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
