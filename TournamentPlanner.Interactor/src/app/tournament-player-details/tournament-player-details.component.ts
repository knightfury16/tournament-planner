import { Component, EventEmitter, Input, OnInit, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { PlayerTabViewType } from '../tournament-details-homepage/tournament-details-homepage.component';
import { PlayerDto, GameStatisticDto, GameTypeDto } from '../tp-model/TpModel';

@Component({
  selector: 'app-tournament-player-details',
  standalone: true,
  imports: [
    CommonModule,
    MatButtonModule,
    MatCardModule,
    MatExpansionModule,
    MatIconModule,
    MatProgressBarModule
  ],
  templateUrl: './tournament-player-details.component.html',
  styleUrl: './tournament-player-details.component.scss'
})
export class TournamentPlayerDetailsComponent implements OnInit {
  @Input() tournamentId?: string;
  @Input() player?: PlayerDto;
  @Output() playerTabChangeEvent = new EventEmitter<PlayerTabViewType>();

  public gameStatistics: GameStatisticDto[] = [];

  ngOnInit() {
    // Generate dummy data for now
    // This will be replaced with API call later
    if (this.player) {
      this.generateDummyGameStatistics();
    }
  }

  public emitTabViewChangeEvent() {
    this.playerTabChangeEvent.emit(PlayerTabViewType.ListView);
  }

  public getWinRatioFormatted(winRatio: number | null | undefined): string {
    if (winRatio !== null && winRatio !== undefined) {
      return `${Math.round(winRatio * 100)}%`;
    }
    return "N/A";
  }

  private generateDummyGameStatistics() {
    // Sample game types
    const gameTypes = [
      { id: '1', name: 'Chess' },
      { id: '2', name: 'Poker' },
      { id: '3', name: 'Table Tennis' },
      { id: '4', name: 'Billiards' }
    ];

    // Generate statistics for each game type
    this.gameStatistics = gameTypes.map(gameType => {
      const gamePlayed = Math.floor(Math.random() * 20) + 1;
      const gameWon = Math.floor(Math.random() * gamePlayed);

      return {
        id: Math.random(),
        player: this.player ?? null,
        gameType: gameType as GameTypeDto,
        gamePlayed: gamePlayed,
        gameWon: gameWon,
        winRatio: gameWon / gamePlayed
      };
    });
  }

  // This method will be used when you implement the actual API call
  // private async loadPlayerGameStatistics() {
  //   if (this.tournamentId && this.player?.id) {
  //     try {
  //       // Call your service to get game statistics
  //       // this.gameStatistics = await this.tournamentService.getPlayerGameStatistics(this.tournamentId, this.player.id);
  //     } catch (error) {
  //       console.error('Failed to load player game statistics', error);
  //     }
  //   }
  // }
}
