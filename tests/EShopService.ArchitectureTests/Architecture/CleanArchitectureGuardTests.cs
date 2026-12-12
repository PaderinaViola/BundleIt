using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace EShopService.ArchitectureTests.Architecture;

public sealed class CleanArchitectureGuardTests
{
    private static readonly Assembly[] DomainAssemblies =
    [
        Assembly.Load("EShopService.Bundles.Domain"),
        Assembly.Load("EShopService.Billing.Domain"),
        Assembly.Load("EShopService.Licensing.Domain")
    ];

    private static readonly Assembly[] ApplicationAssemblies =
    [
        Assembly.Load("EShopService.Bundles.Application"),
        Assembly.Load("EShopService.Billing.Application"),
        Assembly.Load("EShopService.Licensing.Application")
    ];

    private static readonly Assembly[] InfrastructureAssemblies =
    [
        Assembly.Load("EShopService.Bundles.Infrastructure"),
        Assembly.Load("EShopService.Billing.Infrastructure")
    ];

    [Fact]
    public void Rule1_DomainAssembliesHaveNoInfrastructureDependencies()
    {
        foreach (var assembly in DomainAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    "EShopService.Bundles.Application",
                    "EShopService.Bundles.Infrastructure",
                    "EShopService.Bundles.Presentation",
                    "EShopService.Billing.Application",
                    "EShopService.Billing.Infrastructure",
                    "EShopService.Billing.Presentation",
                    "EShopService.Licensing.Application",
                    "EShopService.Licensing.Infrastructure",
                    "Microsoft.EntityFrameworkCore")
                .GetResult();

            Assert.True(result.IsSuccessful, DescribeFailure("Domain dependency", assembly, result));
        }
    }

    [Fact]
    public void Rule2_DomainEntitiesAggregatesAndValueObjectsHaveNoPublicSetters()
    {
        var violations = DomainAssemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(IsDomainModelType)
            .Where(type => !typeof(Exception).IsAssignableFrom(type))
            .SelectMany(type => type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(property => property.SetMethod?.IsPublic == true)
                .Select(property => $"{type.FullName}.{property.Name}"))
            .ToArray();

        Assert.True(violations.Length == 0,
            $"Domain model types must not expose public setters: {string.Join(", ", violations)}");
    }

    [Fact]
    public void Rule3_DomainExceptionsAreSealedAndInheritFromDomainException()
    {
        var violations = new List<string>();

        foreach (var assembly in DomainAssemblies)
        {
            var domainExceptionTypes = assembly.GetTypes()
                .Where(type => type.Name == "DomainException")
                .ToArray();

            var exceptionTypes = assembly.GetTypes()
                .Where(type => type.Namespace?.EndsWith(".Domain.Exceptions", StringComparison.Ordinal) == true)
                .Where(type => typeof(Exception).IsAssignableFrom(type) && !type.IsAbstract);

            foreach (var type in exceptionTypes)
            {
                var domainException = domainExceptionTypes.FirstOrDefault(exceptionType => exceptionType.IsAssignableFrom(type));
                if (domainException is null || !type.IsSealed)
                {
                    violations.Add(type.FullName ?? type.Name);
                }
            }
        }

        Assert.True(violations.Count == 0,
            $"Domain exceptions must be sealed DomainException subclasses: {string.Join(", ", violations)}");
    }

    [Fact]
    public void Rule4_InfrastructureAdaptersAndRepositoriesAreNotPublic()
    {
        foreach (var assembly in InfrastructureAssemblies)
        {
            var results = new[]
            {
                Types.InAssembly(assembly).That().HaveNameEndingWith("Repository").Should().NotBePublic().GetResult(),
                Types.InAssembly(assembly).That().HaveNameEndingWith("DbContext").Should().NotBePublic().GetResult(),
                Types.InAssembly(assembly).That().ResideInNamespaceMatching(@"\.Infrastructure\.Acl").Should().NotBePublic().GetResult()
            };

            Assert.True(results.All(result => result.IsSuccessful),
                $"Infrastructure boundary types must not be public in {assembly.GetName().Name}: " +
                string.Join(", ", results.SelectMany(result => result.FailingTypes ?? []).Select(type => type.FullName)));
        }
    }

    [Fact]
    public void Rule5_DomainAndApplicationAssembliesContainNoForeignDtoTypes()
    {
        var violations = DomainAssemblies
            .Concat(ApplicationAssemblies)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.Name.EndsWith("_DTO", StringComparison.Ordinal))
            .Select(type => type.FullName ?? type.Name)
            .ToArray();

        Assert.True(violations.Length == 0,
            $"Foreign *_DTO types must not cross Domain or Application boundaries: {string.Join(", ", violations)}");
    }

    private static bool IsDomainModelType(Type type) =>
        type.IsClass &&
        (type.Namespace?.Contains(".Domain.Aggregates", StringComparison.Ordinal) == true ||
         type.Namespace?.Contains(".Domain.Entities", StringComparison.Ordinal) == true ||
         type.Namespace?.Contains(".Domain.ValueObjects", StringComparison.Ordinal) == true);

    private static string DescribeFailure(string rule, Assembly assembly, TestResult result) =>
        $"{rule} rule failed for {assembly.GetName().Name}: {string.Join(", ", (result.FailingTypes ?? []).Select(type => type.FullName))}";
}
