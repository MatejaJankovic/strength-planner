import { ActivatedRouteSnapshot, BaseRouteReuseStrategy } from '@angular/router';

/** The one route whose screen holds state for a single id and reads that id once. */
export const SESSION_ROUTE_PATH = 'session/:id';

/**
 * Builds the workout screen again when the workout changes.
 *
 * The router reuses a component when only a route parameter changes. The workout screen reads its
 * session id once and keeps drafts, the rest timer, the wake lock and the set queue state for that
 * workout, so going from one workout straight to another (opening the one already under way, or the
 * back button after it) changed the address and left the old workout on screen, with buttons acting
 * on it. Found live in #177. Every other route keeps the default behaviour.
 */
export class SessionRouteReuseStrategy extends BaseRouteReuseStrategy {
  override shouldReuseRoute(future: ActivatedRouteSnapshot, curr: ActivatedRouteSnapshot): boolean {
    if (future.routeConfig?.path === SESSION_ROUTE_PATH && curr.routeConfig?.path === SESSION_ROUTE_PATH) {
      return future.paramMap.get('id') === curr.paramMap.get('id');
    }

    return super.shouldReuseRoute(future, curr);
  }
}
