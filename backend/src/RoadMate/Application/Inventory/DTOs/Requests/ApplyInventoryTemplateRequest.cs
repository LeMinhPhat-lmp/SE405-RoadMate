namespace RoadMate.Application.Inventory.DTOs.Requests;

public sealed record ApplyInventoryTemplateRequest(
  string TemplateKey,
  string? Scope = null);
