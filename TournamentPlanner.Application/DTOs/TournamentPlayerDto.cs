using TournamentPlanner.Domain.Entities;

namespace TournamentPlanner.Application.DTOs;

public class TournamentPlayerDto : PlayerDto
{
    public int? GamePlayed { get; set; }
    public int? GameWon { get; set; }
    public double? WinRatio { get; set; }

    public static TournamentPlayerDto MapPlayerToTournamentPlayerDto(
        GameStatistic tournamentGameTypeGameStat,
        PlayerDto player
    )
    {
        return new TournamentPlayerDto
        {
            Name = player.Name,
            Age = player.Age,
            Email = player.Email,
            GamePlayed = tournamentGameTypeGameStat.GamePlayed,
            GameWon = tournamentGameTypeGameStat.GameWon,
            WinRatio = tournamentGameTypeGameStat.WinRatio,
        };
    }
}
