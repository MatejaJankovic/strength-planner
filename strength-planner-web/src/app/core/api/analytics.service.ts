import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from './api-base';
import {
  BlockSummaryDto,
  E1rmExerciseDto,
  E1rmPointDto,
  PersonalRecordDto,
  TrendDto,
  VolumeItemDto,
  WeeklyTonnageDto,
} from '../models/analytics.models';

@Injectable({ providedIn: 'root' })
export class AnalyticsService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = inject(API_BASE_URL);

  /** Vežbe koje imaju bar jedan maksimum, od poslednje rađene. */
  e1rmExercises(): Observable<E1rmExerciseDto[]> {
    return this.http.get<E1rmExerciseDto[]>(`${this.apiUrl}/analytics/e1rm`);
  }

  e1rmTrend(exerciseId: string): Observable<E1rmPointDto[]> {
    return this.http.get<E1rmPointDto[]>(`${this.apiUrl}/analytics/e1rm/${exerciseId}`);
  }

  volume(mesocycleId: string, week: number): Observable<VolumeItemDto[]> {
    const params = new HttpParams().set('mesocycleId', mesocycleId).set('week', week);
    return this.http.get<VolumeItemDto[]>(`${this.apiUrl}/analytics/volume`, { params });
  }

  /** Vraca naucene MEV/MRV granice na podrazumevane vrednosti. */
  resetVolumeLandmarks(): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/analytics/volume/landmarks/reset`, {});
  }

  personalRecords(): Observable<PersonalRecordDto[]> {
    return this.http.get<PersonalRecordDto[]>(`${this.apiUrl}/analytics/prs`);
  }

  /** Tonaža i serije po kalendarskim nedeljama kroz sve blokove; `weeks` 0 je cela istorija. */
  trend(weeks: number): Observable<TrendDto> {
    return this.http.get<TrendDto>(`${this.apiUrl}/analytics/trend`, {
      params: new HttpParams().set('weeks', weeks),
    });
  }

  /** Treninzi, tonaža, promena procene i rekordi jednog bloka. */
  blockSummary(mesocycleId: string): Observable<BlockSummaryDto> {
    return this.http.get<BlockSummaryDto>(`${this.apiUrl}/analytics/block-summary`, {
      params: new HttpParams().set('mesocycleId', mesocycleId),
    });
  }

  tonnage(mesocycleId: string): Observable<WeeklyTonnageDto[]> {
    const params = new HttpParams().set('mesocycleId', mesocycleId);
    return this.http.get<WeeklyTonnageDto[]>(`${this.apiUrl}/analytics/tonnage`, { params });
  }
}
