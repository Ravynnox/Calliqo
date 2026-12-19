import { useEffect, useRef } from 'react'
import { zodResolver } from '@hookform/resolvers/zod'
import {
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import {
  ApiError,
  getTeam,
  renameTeam,
  renameTeamRequestSchema,
} from '../../lib/api'
import type {
  RenameTeamRequest,
  TeamSummary,
} from '../../lib/api'

function TeamMessage({
  forbidden = false,
  teamId,
}: {
  forbidden?: boolean
  teamId?: string
}) {
  return (
    <section className="max-w-xl space-y-5">
      <h1 className="text-3xl font-bold tracking-tight">
        {forbidden
          ? 'Team owner permission required'
          : 'Team unavailable'}
      </h1>

      <p className="text-slate-600">
        {forbidden
          ? 'Only a current team owner can change this name.'
          : 'This team could not be found or you no longer have access.'}
      </p>

      <Link
        to={forbidden && teamId ? `/teams/${teamId}` : '/'}
        className="inline-flex min-h-11 items-center font-medium underline underline-offset-4"
      >
        {forbidden ? 'Back to team' : 'Back to teams'}
      </Link>
    </section>
  )
}

function RenameTeamForm({
  team,
  userId,
}: {
  team: TeamSummary
  userId: string
}) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const inFlight = useRef(false)
  const active = useRef(true)

  useEffect(() => {
    active.current = true

    return () => {
      active.current = false
    }
  }, [])

  const form = useForm<RenameTeamRequest>({
    resolver: zodResolver(renameTeamRequestSchema),
    defaultValues: {
      name: team.name,
    },
  })

  const mutation = useMutation({
    mutationFn: (values: RenameTeamRequest) =>
      renameTeam(team.id, values),
    retry: false,
  })

  const busy = form.formState.isSubmitting || mutation.isPending
  const errors = form.formState.errors

  const submit = async (values: RenameTeamRequest) => {
    if (inFlight.current) {
      return
    }

    inFlight.current = true
    form.clearErrors('root')

    try {
      const updated = await mutation.mutateAsync(values)
      const detailKey = ['team', userId, team.id]

      // Stop an older detail request from replacing the saved response.
      await queryClient.cancelQueries({
        queryKey: detailKey,
        exact: true,
      })

      queryClient.setQueryData(detailKey, updated)

      await Promise.all([
        queryClient.invalidateQueries({
          queryKey: detailKey,
          exact: true,
        }),
        queryClient.invalidateQueries({
          queryKey: ['teams', userId],
          exact: true,
        }),
      ])

      if (active.current) {
        navigate(`/teams/${updated.id}`, { replace: true })
      }
    } catch (error) {
      if (!active.current) {
        return
      }

      if (
        error instanceof ApiError &&
        [401, 403, 404].includes(error.status)
      ) {
        // 401 uses the existing global sign-in handling.
        // 403/404 replace the form with the message below.
        return
      }

      if (error instanceof ApiError && error.status === 400) {
        const message = error.problem?.errors?.name?.[0]

        if (message) {
          form.setError('name', {
            type: 'server',
            message,
          })
        } else {
          form.setError('root.server', {
            message:
              error.problem?.detail ??
              'Check the team name and try again.',
          })
        }

        return
      }

      form.setError('root.server', {
        message:
          "We couldn't confirm the name change. Check the team before trying again.",
      })
    } finally {
      inFlight.current = false
    }
  }

  if (mutation.error instanceof ApiError) {
    if (mutation.error.status === 403) {
      return <TeamMessage forbidden teamId={team.id} />
    }

    if (mutation.error.status === 404) {
      return <TeamMessage />
    }
  }

  return (
    <section className="max-w-2xl space-y-8">
      <div className="space-y-3">
        <p className="break-words text-sm font-medium text-slate-600">
          {team.organizationName}
        </p>
        <h1 className="text-3xl font-bold tracking-tight sm:text-4xl">
          Edit team name
        </h1>
      </div>

      <form
        noValidate
        aria-busy={busy}
        onSubmit={(event) => {
          void form.handleSubmit(submit)(event)
        }}
        className="space-y-6 rounded-2xl border border-slate-200 bg-white p-5 sm:p-8"
      >
        <fieldset disabled={busy} className="space-y-2">
          <Label htmlFor="edit-team-name">Team name</Label>
          <Input
            id="edit-team-name"
            className="min-h-11"
            autoComplete="off"
            required
            maxLength={120}
            aria-invalid={Boolean(errors.name)}
            aria-describedby={
              errors.name
                ? 'team-name-hint team-name-error'
                : 'team-name-hint'
            }
            {...form.register('name')}
          />
          <p id="team-name-hint" className="text-sm text-slate-600">
            Use up to 120 characters.
          </p>

          {errors.name && (
            <p
              id="team-name-error"
              role="alert"
              className="text-sm text-red-700"
            >
              {errors.name.message}
            </p>
          )}
        </fieldset>

        {errors.root?.server?.message && (
          <p
            role="alert"
            className="rounded-lg border border-red-200 bg-red-50 p-4 text-sm text-red-800"
          >
            {errors.root.server.message}
          </p>
        )}

        <div className="flex flex-col gap-3 sm:flex-row">
          <Button
            type="submit"
            disabled={busy}
            className="min-h-11"
          >
            {busy ? 'Saving...' : 'Save changes'}
          </Button>

          <Button
            type="button"
            variant="outline"
            disabled={busy}
            className="min-h-11"
            onClick={() => navigate(`/teams/${team.id}`)}
          >
            Cancel
          </Button>
        </div>
      </form>
    </section>
  )
}

export default function EditTeamPage({
  userId,
}: {
  userId: string
}) {
  const { teamId = '' } = useParams()
  const validId = z.uuid().safeParse(teamId).success

  const team = useQuery({
    queryKey: ['team', userId, teamId],
    queryFn: ({ signal }) => getTeam(teamId, signal),
    enabled: validId,
  })

  if (!validId) {
    return <TeamMessage />
  }

  if (team.isPending) {
    return <p role="status">Loading team...</p>
  }

  if (team.isError) {
    if (
      team.error instanceof ApiError &&
      team.error.status === 404
    ) {
      return <TeamMessage />
    }

    return (
      <section role="alert" className="space-y-5">
        <h1 className="text-3xl font-bold">
          Unable to load team settings
        </h1>
        <p className="text-slate-600">
          Check your connection and try again.
        </p>
        <Button
          type="button"
          className="min-h-11"
          onClick={() => void team.refetch()}
        >
          Try again
        </Button>
      </section>
    )
  }

  if (team.data.role !== 'Owner') {
    return <TeamMessage forbidden teamId={teamId} />
  }

  return (
    <RenameTeamForm
      key={`${userId}:${team.data.id}`}
      team={team.data}
      userId={userId}
    />
  )
}