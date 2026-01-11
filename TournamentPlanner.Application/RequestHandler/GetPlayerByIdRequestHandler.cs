using AutoMapper;
using TournamentPlanner.Application.Common.Interfaces;
using TournamentPlanner.Application.DTOs;
using TournamentPlanner.Application.Request;
using TournamentPlanner.Domain.Entities;
using TournamentPlanner.Mediator;

namespace TournamentPlanner.Application.RequestHandler
{
    public class GetPlayerByIdRequestHandler : IRequestHandler<GetPlayerByIdRequest, FullPlayerDto>
    {
        private readonly IRepository<Player> _playerRepository;
        private readonly IRepository<GameStatistic> _gameStatRepository;
        private readonly IMapper _mapper;

        public GetPlayerByIdRequestHandler(
            IRepository<Player> playerRepository,
            IMapper mapper,
            IRepository<GameStatistic> gameStatRepository
        )
        {
            _playerRepository = playerRepository;
            _mapper = mapper;
            _gameStatRepository = gameStatRepository;
        }

        public async Task<FullPlayerDto?> Handle(
            GetPlayerByIdRequest request,
            CancellationToken cancellationToken = default
        )
        {
            var player = await _playerRepository.GetAllAsync(
                player => player.Id == request.id,
                [nameof(Player.Tournaments)]
            );

            if (player == null || !player.Any())
                return null;

            var playerDto = _mapper.Map<FullPlayerDto>(player.First());

            var gameStat = (
                await _gameStatRepository.GetAllAsync(
                    gs => gs.PlayerId == request.id,
                    [nameof(GameStatistic.GameType)]
                )
            ).ToList();

            var gameStatDto = _mapper.Map<List<GameStatisticDto>>(gameStat);

            playerDto.GameStatistics = gameStatDto;

            return playerDto;
        }
    }
}

