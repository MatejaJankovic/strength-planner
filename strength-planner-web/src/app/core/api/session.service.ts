import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from './api-base';
import {
  AddSetLogRequest,
  AddableExercisesDto,
  CompleteSessionResultDto,
  ExerciseAlternativeDto,
  SessionRevisionResultDto,
  SetLogDto,
  WorkoutSessionDto,
} from '../models/training.models';

@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = inject(API_BASE_URL);

  getById(id: string): Observable<WorkoutSessionDto> {
    return this.http.get<WorkoutSessionDto>(`${this.apiUrl}/sessions/${id}`);
  }

  start(id: string): Observable<WorkoutSessionDto> {
    return this.http.post<WorkoutSessionDto>(`${this.apiUrl}/sessions/${id}/start`, {});
  }

  /**
   * Završava trening. `perceivedFatigue` (1-5) je neobavezan odgovor o umoru i mora da stigne uz završetak:
   * ocena umora nedelje se računa kad se završi njen poslednji trening.
   */
  complete(id: string, perceivedFatigue: number | null = null): Observable<CompleteSessionResultDto> {
    return this.http.post<CompleteSessionResultDto>(
      `${this.apiUrl}/sessions/${id}/complete`,
      perceivedFatigue === null ? {} : { perceivedFatigue },
    );
  }

  /** Čuva ispravku završenog treninga: procena, težine i ocena nedelje se računaju iznova. */
  revise(id: string): Observable<SessionRevisionResultDto> {
    return this.http.post<SessionRevisionResultDto>(`${this.apiUrl}/sessions/${id}/revise`, {});
  }

  skip(id: string): Observable<WorkoutSessionDto> {
    return this.http.post<WorkoutSessionDto>(`${this.apiUrl}/sessions/${id}/skip`, {});
  }

  /** Vraća na plan trening započet greškom; server odbija ako u njemu ima ijedna serija. */
  cancelStart(id: string): Observable<WorkoutSessionDto> {
    return this.http.post<WorkoutSessionDto>(`${this.apiUrl}/sessions/${id}/cancel-start`, {});
  }

  unskip(id: string): Observable<WorkoutSessionDto> {
    return this.http.post<WorkoutSessionDto>(`${this.apiUrl}/sessions/${id}/unskip`, {});
  }

  alternatives(planId: string): Observable<ExerciseAlternativeDto[]> {
    return this.http.get<ExerciseAlternativeDto[]>(`${this.apiUrl}/sessions/plans/${planId}/alternatives`);
  }

  /**
   * Menja vežbu do kraja bloka, ili samo u ovom treningu, i vraća trening iz koga je zamena tražena.
   * Izbor vežbe bloka posle zamene samo za ovaj trening tu zamenu poništava.
   */
  substitute(planId: string, exerciseId: string, thisSessionOnly = false): Observable<WorkoutSessionDto> {
    return this.http.post<WorkoutSessionDto>(`${this.apiUrl}/sessions/plans/${planId}/substitute`, {
      exerciseId,
      thisSessionOnly,
    });
  }

  /** Vežbe koje smeju da se dodaju u dan ovog treninga, za ostatak bloka. */
  addableExercises(sessionId: string): Observable<AddableExercisesDto> {
    return this.http.get<AddableExercisesDto>(`${this.apiUrl}/sessions/${sessionId}/addable-exercises`);
  }

  /** Dodaje vežbu u ovaj i u svaki sledeći trening istog dana; vraća trening iz koga je dodata. */
  addExercise(sessionId: string, exerciseId: string): Observable<WorkoutSessionDto> {
    return this.http.post<WorkoutSessionDto>(`${this.apiUrl}/sessions/${sessionId}/exercises`, {
      exerciseId,
    });
  }

  /** Uklanja vežbu iz ovog i iz svakog sledećeg treninga istog dana; vraća trening iz koga je uklonjena. */
  removeExercise(planId: string): Observable<WorkoutSessionDto> {
    return this.http.delete<WorkoutSessionDto>(`${this.apiUrl}/sessions/plans/${planId}`);
  }

  addSet(planId: string, request: AddSetLogRequest): Observable<SetLogDto> {
    return this.http.post<SetLogDto>(`${this.apiUrl}/exercise-plans/${planId}/sets`, request);
  }

  // UpdateSetLogRequest has the same shape as AddSetLogRequest.
  updateSet(setId: string, request: AddSetLogRequest): Observable<SetLogDto> {
    return this.http.put<SetLogDto>(`${this.apiUrl}/sets/${setId}`, request);
  }

  deleteSet(setId: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/sets/${setId}`);
  }
}
