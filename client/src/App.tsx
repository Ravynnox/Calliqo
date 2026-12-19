import type { ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, Route, Routes, useParams } from 'react-router'
import { z } from 'zod'
import { ApiError, getSession, getTeam, getTeams } from './lib/api'
import CreateOrganizationPage from './features/organization/CreateOrganizationPage'
import EditTeamPage from './features/teams/EditTeamPage'
import DeleteTeamPage from './features/teams/DeleteTeamPage'

const actionClass =
  'inline-flex min-h-11 items-center justify-center rounded-lg ' +
  'bg-slate-900 px-5 py-3 text-sm font-semibold text-white ' +
  'hover:bg-slate-700 focus-visible:outline-2 ' +
  'focus-visible:outline-offset-4 focus-visible:outline-slate-900'

function Frame({
  children,
  signedIn = false,
}: {
  children: ReactNode
  signedIn?: boolean
}) {
  return (
    <div className="min-h-svh">
      <a
        href="#main-content"
        className="sr-only focus:not-sr-only focus:block focus:p-4"
      >
        Skip to content
      </a>

      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-5xl items-center justify-between gap-4 px-5 py-4">
          <Link
            to="/"
            className="text-xl font-bold tracking-tight focus-visible:outline-2 focus-visible:outline-offset-4"
          >
            Calliqo
          </Link>

          {signedIn && (
            <a
              href="/auth/logout"
              className="inline-flex min-h-11 items-center px-3 text-sm font-medium underline-offset-4 hover:underline"
            >
              Sign out
            </a>
          )}
        </div>
      </header>

      <main
        id="main-content"
        className="mx-auto max-w-5xl px-5 py-10 sm:py-14"
      >
        {children}
      </main>
    </div>
  )
}

function UnavailableTeam() {
  return (
    <section className="space-y-5">
      <h1 className="text-3xl font-bold tracking-tight">
        Team unavailable
      </h1>
      <p className="text-slate-600">
        This team could not be found or you no longer have access.
      </p>
      <Link to="/" className={actionClass}>
        Back to teams
      </Link>
    </section>
  )
}

function RequestError({
  error,
  onRetry,
}: {
  error: unknown
  onRetry: () => void
}) {
  if (error instanceof ApiError && error.status === 404) {
    return <UnavailableTeam />
  }

  return (
    <section role="alert" className="space-y-5">
      <h1 className="text-3xl font-bold tracking-tight">
        Unable to load your workspace
      </h1>
      <p className="text-slate-600">
        Check your connection and try again.
      </p>
      <button
        type="button"
        className={actionClass}
        onClick={onRetry}
      >
        Try again
      </button>
    </section>
  )
}

function TeamsPage({
  userId,
  emailVerified,
}: {
  userId: string
  emailVerified: boolean
}) {
  const teams = useQuery({
    queryKey: ['teams', userId],
    queryFn: ({ signal }) => getTeams(signal),
  })

  if (teams.isPending) {
    return <p role="status">Loading your teams…</p>
  }

  if (teams.isError) {
    return (
      <RequestError
        error={teams.error}
        onRetry={() => void teams.refetch()}
      />
    )
  }

  return (
    <section className="space-y-8">
      <div className="flex flex-wrap items-start justify-between gap-5">
        <div className="space-y-2">
          <h1 className="text-3xl font-bold tracking-tight sm:text-4xl">
            Your teams
          </h1>
          <p className="text-slate-600">
            Choose a team to open its workspace.
          </p>
        </div>

        {emailVerified && (
          <Link to="/organizations/new" className={actionClass}>
            Create organization
          </Link>
        )}
      </div>

      {teams.data.length === 0 ? (
        <div className="rounded-2xl border border-dashed border-slate-300 bg-white p-8">
          <h2 className="text-lg font-semibold">No teams yet</h2>
          <p className="mt-2 text-slate-600">
            {emailVerified
              ? 'Create an organization and its first team to get started.'
              : 'Verify your email before creating your organization.'}
          </p>
        </div>
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {teams.data.map((team) => (
            <li key={team.id}>
              <Link
                to={`/teams/${team.id}`}
                className="block h-full rounded-2xl border border-slate-200 bg-white p-6 transition hover:border-slate-400 hover:shadow-sm focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-slate-900"
              >
                <h2 className="break-words text-xl font-semibold">
                  {team.name}
                </h2>
                <p className="mt-2 break-words text-sm text-slate-600">
                  {team.organizationName}
                </p>
                <p className="mt-5 text-sm font-medium">
                  {team.role}
                </p>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

function TeamPage({ userId }: { userId: string }) {
  const { teamId = '' } = useParams()
  const validId = z.uuid().safeParse(teamId).success

  const team = useQuery({
    queryKey: ['team', userId, teamId],
    queryFn: ({ signal }) => getTeam(teamId, signal),
    enabled: validId,
  })

  if (!validId) {
    return <UnavailableTeam />
  }

  if (team.isPending) {
    return <p role="status">Loading team…</p>
  }

  if (team.isError) {
    return (
      <RequestError
        error={team.error}
        onRetry={() => void team.refetch()}
      />
    )
  }

  return (
    <section className="space-y-8">
      <Link
        to="/"
        className="inline-flex min-h-11 items-center text-sm font-medium underline underline-offset-4"
      >
        Back to teams
      </Link>

      <div className="space-y-2">
        <p className="break-words text-sm font-medium text-slate-600">
          {team.data.organizationName}
        </p>
        <h1 className="break-words text-3xl font-bold tracking-tight sm:text-4xl">
          {team.data.name}
        </h1>
      </div>

      <div className="rounded-2xl border border-slate-200 bg-white p-6">
        <h2 className="text-lg font-semibold">Team overview</h2>
        <dl className="mt-5">
          <dt className="text-sm text-slate-600">Your role</dt>
          <dd className="mt-1 font-medium">{team.data.role}</dd>
        </dl>
      </div>
      {team.data.role === 'Owner' && (
        <div className="flex flex-wrap gap-3">
          <Link
            to={`/teams/${team.data.id}/settings`}
            className={actionClass}
          >
            Edit team name
          </Link>

          <Link
            to={`/teams/${team.data.id}/delete`}
            className="inline-flex min-h-11 items-center justify-center rounded-lg border border-red-300 px-5 py-3 text-sm font-semibold text-red-700 hover:bg-red-50 focus-visible:outline-2 focus-visible:outline-offset-4"
          >
            Delete team
          </Link>
        </div>
      )}
    </section>
  )
}

export default function App() {
  const session = useQuery({
    queryKey: ['session'],
    queryFn: ({ signal }) => getSession(signal),
  })

  if (session.isPending) {
    return (
      <Frame>
        <p role="status">Checking your session…</p>
      </Frame>
    )
  }

  if (session.isError) {
    return (
      <Frame>
        <RequestError
          error={session.error}
          onRetry={() => void session.refetch()}
        />
      </Frame>
    )
  }

  if (session.data === null) {
    return (
      <Frame>
        <section className="max-w-xl space-y-6">
          <p className="text-sm font-semibold uppercase tracking-widest text-slate-500">
            American football coaching
          </p>
          <h1 className="text-4xl font-bold tracking-tight sm:text-5xl">
            Your coaching workspace
          </h1>
          <p className="text-lg leading-relaxed text-slate-600">
            Sign in to access your teams.
          </p>
          <a href="/auth/login" className={actionClass}>
            Sign in or create an account
          </a>
        </section>
      </Frame>
    )
  }

  return (
    <Frame signedIn>
      {!session.data.emailVerified && (
        <p
          role="status"
          className="mb-8 rounded-lg border border-amber-200 bg-amber-50 p-4 text-sm text-amber-950"
        >
          Verify your email before creating an organization.
        </p>
      )}

      <Routes>
        <Route
          path="/"
          element={
            <TeamsPage
              userId={session.data.userId}
              emailVerified={session.data.emailVerified}
            />
          }
        />
        <Route
          path="/organizations/new"
          element={
            <CreateOrganizationPage session={session.data} />
          }
        />
        <Route
          path="/teams/:teamId/settings"
          element={
            <EditTeamPage userId={session.data.userId} />
          }
        />
        <Route
          path="/teams/:teamId"
          element={<TeamPage userId={session.data.userId} />}
        />
        <Route
          path="*"
          element={
            <section className="space-y-5">
              <h1 className="text-3xl font-bold">Page not found</h1>
              <Link to="/" className={actionClass}>
                Back to teams
              </Link>
            </section>
          }
        />
        <Route
          path="/teams/:teamId/delete"
          element={
            <DeleteTeamPage userId={session.data.userId} />
          }
        />
      </Routes>
    </Frame>
  )
}