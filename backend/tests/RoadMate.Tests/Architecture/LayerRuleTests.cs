using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using NetArchTest.Rules;
using RoadMate.Domain.Abstractions;

namespace RoadMate.Tests.Architecture;

/// <summary>Dependency and hygiene rules (P13). Combines IL-level NetArchTest/reflection rules with source scans.</summary>
public class LayerRuleTests
{
  private static readonly Assembly RoadMateAssembly = typeof(Entity).Assembly;

  private static void NoViolations(List<string> v) => Assert.True(v.Count == 0, "Vi phạm:\n  " + string.Join("\n  ", v));

  private static void AssertArch(TestResult result, string ruleName)
  {
    var failing = result.FailingTypeNames ?? [];
    Assert.True(result.IsSuccessful, $"Vi phạm {ruleName}:\n  " + string.Join("\n  ", failing));
  }

  private static readonly string[] DomainForbiddenDependencies =
    ["Microsoft", "Npgsql", "Google", "FirebaseAdmin", "Serilog", "System.Net.Http", "System.Text.Json", "RoadMate.Application", "RoadMate.Infrastructure", "RoadMate.Api"];

  [Fact, Trait("Scenario", "ARCH-01")]
  public void Domain_depends_on_nothing_but_the_BCL()
  {
    var result = Types.InAssembly(RoadMateAssembly)
      .That().ResideInNamespace("RoadMate.Domain")
      .ShouldNot().HaveDependencyOnAny(DomainForbiddenDependencies)
      .GetResult();
    AssertArch(result, "ARCH-01");
  }

  [Fact, Trait("Scenario", "ARCH-02")]
  public void Domain_entities_have_no_public_setters()
  {
    var violations = new List<string>();
    foreach (var type in RoadMateAssembly.GetTypes().Where(t => t.Namespace is not null && t.Namespace.StartsWith("RoadMate.Domain", StringComparison.Ordinal) && typeof(Entity).IsAssignableFrom(t)))
    {
      foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
      {
        var setMethod = property.SetMethod;
        if (setMethod is null || !setMethod.IsPublic) continue;
        var isInitOnly = setMethod.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));
        if (!isInitOnly)
        {
          violations.Add($"{type.FullName}.{property.Name} có public setter");
        }
      }
    }
    NoViolations(violations);
  }

  private static readonly string[] AppForbiddenDependencies =
    ["Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore", "Google", "FirebaseAdmin", "Serilog", "System.Net.Http", "StackExchange.Redis", "RoadMate.Infrastructure", "RoadMate.Api"];

  [Fact, Trait("Scenario", "ARCH-03")]
  public void Application_does_not_reference_infrastructure_or_frameworks()
  {
    var result = Types.InAssembly(RoadMateAssembly)
      .That().ResideInNamespace("RoadMate.Application")
      .ShouldNot().HaveDependencyOnAny(AppForbiddenDependencies)
      .GetResult();
    AssertArch(result, "ARCH-03");
  }

  [Fact, Trait("Scenario", "ARCH-04")]
  public void Infrastructure_does_not_reference_api()
  {
    var result = Types.InAssembly(RoadMateAssembly)
      .That().ResideInNamespace("RoadMate.Infrastructure")
      .ShouldNot().HaveDependencyOn("RoadMate.Api")
      .GetResult();
    AssertArch(result, "ARCH-04");
  }

  [Fact, Trait("Scenario", "ARCH-05")]
  public void Only_the_composition_root_touches_infrastructure()
  {
    var result = Types.InAssembly(RoadMateAssembly)
      .That().ResideInNamespace("RoadMate.Api")
      .And().DoNotResideInNamespace("RoadMate.Api.Startup")
      .And().DoNotHaveName("Program")
      .ShouldNot().HaveDependencyOn("RoadMate.Infrastructure")
      .GetResult();
    AssertArch(result, "ARCH-05");
  }

  [Fact, Trait("Scenario", "ARCH-06")]
  public void Controllers_depend_only_on_application_services_not_repositories_or_uow()
  {
    var violations = new List<string>();
    var controllerTypes = RoadMateAssembly.GetTypes()
      .Where(t => t.IsClass && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t));
    foreach (var controller in controllerTypes)
    {
      foreach (var parameter in controller.GetConstructors().SelectMany(c => c.GetParameters()))
      {
        var name = parameter.ParameterType.Name;
        if (Regex.IsMatch(name, @"^(I\w+Repository|IUnitOfWork|AppDbContext|I\w+ReadModel)$"))
        {
          violations.Add($"{controller.Name} phụ thuộc trực tiếp vào {name}");
        }
      }
    }
    NoViolations(violations);
  }

  [Fact, Trait("Scenario", "ARCH-07")]
  public void No_direct_clock_access_outside_TimeProvider() => NoViolations(SourceScan.Violations(
    SourceScan.Layer("Domain").Concat(SourceScan.Layer("Application")).Concat(SourceScan.Layer("Api")),
    f => f.Lines.Select((l, i) => (l, i)).Where(t => !t.l.TrimStart().StartsWith("//") && !t.l.TrimStart().StartsWith("///") && Regex.IsMatch(t.l, @"\b(DateTime|DateTimeOffset)\.(UtcNow|Now|Today)\b"))
      .Select(t => $"dòng {t.i + 1}: {t.l.Trim()}")));

  private static bool IsNonCollaborator(Type parameterType)
  {
    var typeName = parameterType.IsGenericType ? parameterType.GetGenericTypeDefinition().Name : parameterType.Name;
    return typeName is "TimeProvider" or "ILogger`1" or "ILogger" or "IOptions`1" or "IOptionsMonitor`1" or "IMemoryCache" or "IAppCache" or "IServiceProvider" or "CancellationToken" or "AlertTiming";
  }

  [Fact, Trait("Scenario", "ARCH-08")]
  public void Services_have_at_most_five_collaborators()
  {
    var violations = new List<string>();
    var serviceTypes = RoadMateAssembly.GetTypes()
      .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic &&
        t.Namespace is not null && t.Namespace.StartsWith("RoadMate.Application", StringComparison.Ordinal) &&
        Regex.IsMatch(t.Name, @"(Service|Processor|Raiser|Planner|Checker|Builder)$"));

    foreach (var serviceType in serviceTypes)
    {
      foreach (var constructor in serviceType.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
      {
        var collaboratorCount = constructor.GetParameters().Count(p => !IsNonCollaborator(p.ParameterType));
        if (collaboratorCount > 5)
        {
          violations.Add($"{serviceType.Name} có {collaboratorCount} collaborator (tối đa 5, không tính TimeProvider/ILogger/IOptions)");
        }
      }
    }
    NoViolations(violations);
  }

  [Fact, Trait("Scenario", "ARCH-09")]
  public void Source_files_stay_small() => NoViolations(SourceScan.Violations(
    SourceScan.Layer("Domain").Concat(SourceScan.Layer("Application")),
    f => f.Lines.Length > 260 ? [$"{f.Lines.Length} dòng (tối đa 260; tách theo trách nhiệm)"] : []));

  [Fact, Trait("Scenario", "ARCH-10")]
  public void No_project_wide_global_usings_of_layer_namespaces() => NoViolations(SourceScan.Violations(
    new[] { "Domain", "Application", "Infrastructure", "Api" }.SelectMany(SourceScan.Layer),
    f => f.Lines.Where(l => Regex.IsMatch(l, @"^\s*global\s+using\s+RoadMate\.")).Select(l => l.Trim())));
}
