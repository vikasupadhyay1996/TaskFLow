namespace TaskFlow.Api.DTOs;

public record ProjectMemberDto(
    Guid Id,
    Guid UserId,
    string Role,
    DateTimeOffset AddedAtUtc
);
