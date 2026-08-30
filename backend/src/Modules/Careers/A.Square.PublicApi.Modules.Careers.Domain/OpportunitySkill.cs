namespace A.Square.PublicApi.Modules.Careers.Domain;

public sealed class OpportunitySkill
{
    public Guid Id { get; set; }

    public Guid OpportunityId { get; set; }

    public required string SkillName { get; set; }

    public int DisplayOrder { get; set; }
}
