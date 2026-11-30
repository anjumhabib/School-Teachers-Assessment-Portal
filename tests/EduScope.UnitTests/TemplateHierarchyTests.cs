using EduScope.Application.Services;
using EduScope.Domain.Entities.Templates;
using Xunit;

namespace EduScope.UnitTests;

public class TemplateHierarchyTests
{
    private readonly TemplateHierarchyValidator _validator = new();

    [Fact]
    public void ValidateNoCycles_ValidHierarchy_ReturnsTrue()
    {
        var root = new TemplateCriterion { Id = Guid.NewGuid(), Title = "Root", ParentId = null };
        var child1 = new TemplateCriterion { Id = Guid.NewGuid(), Title = "Child 1", ParentId = root.Id };
        var grandChild = new TemplateCriterion { Id = Guid.NewGuid(), Title = "Grandchild", ParentId = child1.Id };

        var criteria = new List<TemplateCriterion> { root, child1, grandChild };

        var isValid = _validator.ValidateNoCycles(criteria, out var error);

        Assert.True(isValid);
        Assert.Null(error);
    }

    [Fact]
    public void ValidateNoCycles_DirectSelfCycle_ReturnsFalse()
    {
        var item = new TemplateCriterion { Id = Guid.NewGuid(), Title = "Self Cyclic Item" };
        item.ParentId = item.Id; // Self-parent

        var criteria = new List<TemplateCriterion> { item };

        var isValid = _validator.ValidateNoCycles(criteria, out var error);

        Assert.False(isValid);
        Assert.NotNull(error);
        Assert.Contains("Circular dependency detected", error);
    }

    [Fact]
    public void ValidateNoCycles_DeepCircularLoop_ReturnsFalse()
    {
        // A -> B -> C -> A
        var idA = Guid.NewGuid();
        var idB = Guid.NewGuid();
        var idC = Guid.NewGuid();

        var a = new TemplateCriterion { Id = idA, Title = "Node A", ParentId = idC };
        var b = new TemplateCriterion { Id = idB, Title = "Node B", ParentId = idA };
        var c = new TemplateCriterion { Id = idC, Title = "Node C", ParentId = idB };

        var criteria = new List<TemplateCriterion> { a, b, c };

        var isValid = _validator.ValidateNoCycles(criteria, out var error);

        Assert.False(isValid);
        Assert.NotNull(error);
        Assert.Contains("Circular dependency detected", error);
    }
}
