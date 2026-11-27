import type { RouteId, RouteParams } from '$app/types'
import * as m from '$lib/paraglide/messages'

type StaticRouteId = {
	[Id in RouteId]: RouteParams<Id> extends Record<string, never> ? Id : never
}[RouteId]

export interface NavigationItem {
	title: string
	routeId: StaticRouteId
	requiresAuth?: boolean
	requiresAdministrationAccess?: boolean
}

interface AppNavigation {
	primary: NavigationItem[]
	settings: NavigationItem[]
}

export const appNavigation: AppNavigation = {
	primary: [
		{
			get title() {
				return m.nav_watched()
			},
			routeId: '/(app)/current-user/watched',
			requiresAuth: true
		},
		{
			get title() {
				return m.nav_bookmarks()
			},
			routeId: '/(app)/current-user/bookmarks',
			requiresAuth: true
		},
		{
			get title() {
				return m.nav_administration()
			},
			routeId: '/(app)/administration',
			requiresAuth: true,
			requiresAdministrationAccess: true
		}
	],
	settings: [
		{
			get title() {
				return m.nav_profile()
			},
			routeId: '/(app)/settings/profile'
		}
	]
}
