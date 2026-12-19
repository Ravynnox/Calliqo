import { useEffect, useRef } from 'react'
import { zodResolver } from '@hookform/resolvers/zod'
import {
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { useForm, useWatch } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { ApiError, deleteTeam, getTeam } from '../../lib/api'
import type { TeamSummary } from '../../lib/api'

type ConfirmationValues = {
  confirmationName: string
}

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
          ? 'Only a current team owner can delete this team.'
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

function DeleteTeamForm({
  team,
  userId,
  onRefresh,
}: {
  team: TeamSummary
  userId: string
  onRefresh: () => Promise<unknown>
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

  const schema = z.object({
    confirmationName: z.string().refine(
      (value) => value === team.name,
      'Enter the team name exactly as shown.',
    ),
  })

  const form = useForm<ConfirmationValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      confirmationName: '',
    },
  })

  const confirmationName = useWatch({
    control: form.control,
    name: 'confirmationName',
  })

  const mutation = useMutation({
    mutationFn: () => deleteTeam(team.id),
    retry: false,
  })

  const busy = form.formState.isSubmitting || mutation.isPending
  const confirmed = confirmationName === team.name
  const errors = form.formState.errors

  const submit = async () => {
    if (inFlight.current) {
      return
    }

    inFlight.current = true
    form.clearErrors('root')

    try {
      await mutation.mutateAsync()

      const detailKey = ['team', userId, team.id]
      const listKey = ['teams', userId]

      await Promise.all([
        queryClient.cancelQueries({
          queryKey: detailKey,
          exact: true,
        }),
        queryClient.cancelQueries({
          queryKey: listKey,
          exact: true,
        }),
      ])

      queryClient.setQueryData<TeamSummary[]>(
        listKey,
        (teams) => teams?.filter((entry) => entry.id !== team.id),
      )

      if (active.current) {
        navigate('/', { replace: true })

        queryClient.removeQueries({
          queryKey: detailKey,
          exact: true,
        })
      } else {
        // Preserve the current route if the user already left.
        queryClient.removeQueries({
          queryKey: detailKey,
          exact: true,
          type: 'inactive',
        })

        void queryClient.invalidateQueries({
          queryKey: detailKey,
          exact: true,
        })
      }

      void queryClient.invalidateQueries({
        queryKey: listKey,
        exact: true,
      })
    } catch (error) {
      if (!active.current) {
        return
      }

      if (error instanceof ApiError && error.status === 400) {
        form.setError('root.server', {
          message:
            error.problem?.detail ??
            'Refresh the page and try again.',
        })
      }

      // Other failures are handled by the views below.
      // The query client handles expired sessions globally.
    } finally {
      inFlight.current = false
    }
  }

  const failure = mutation.error

  if (failure instanceof ApiError) {
    if (failure.status === 403) {
      return <TeamMessage forbidden teamId={team.id} />
    }

    if (failure.status === 404) {
      return <TeamMessage />
    }
  }

  if (
    failure &&
    !(
      failure instanceof ApiError &&
      [400, 401].includes(failure.status)
    )
  ) {
    const conflict =
      failure instanceof ApiError && failure.status === 409

    return (
      <section role="alert" className="max-w-xl space-y-5">
        <h1 className="text-3xl font-bold tracking-tight">
          {conflict
            ? 'Refresh team before deleting'
            : 'Check the team before trying again'}
        </h1>

        <p className="text-slate-600">
          {conflict
            ? failure.problem?.detail ??
              'The team changed or still has related records.'
            : "We couldn't confirm whether the team was deleted."}
        </p>

        <p className="text-slate-600">
          Refresh the team to check its current state. You will need
          to confirm its name again before another deletion attempt.
        </p>

        <div className="flex flex-wrap items-center gap-4">
          <Button
            type="button"
            className="min-h-11"
            onClick={() => {
              form.reset({ confirmationName: '' })
              mutation.reset()
              void onRefresh()
            }}
          >
            Refresh team
          </Button>

          <Link
            to="/"
            className="inline-flex min-h-11 items-center font-medium underline underline-offset-4"
          >
            Back to teams
          </Link>
        </div>
      </section>
    )
  }

  return (
    <section className="max-w-2xl space-y-8">
      <div className="space-y-3">
        <p className="break-words text-sm font-medium text-slate-600">
          {team.organizationName}
        </p>
        <h1 className="text-3xl font-bold tracking-tight sm:text-4xl">
          Delete team
        </h1>
      </div>

      <div className="space-y-3 rounded-xl border border-red-200 bg-red-50 p-5 text-red-950">
        <p className="break-words font-semibold">{team.name}</p>
        <p>
          Deleting this team permanently removes it and everyone’s
          access to it. This cannot be undone.
        </p>
        <p>Your organization and other teams remain.</p>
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
          <Label htmlFor="delete-team-confirmation">
            Confirm team name
          </Label>

          <Input
            id="delete-team-confirmation"
            className="min-h-11"
            autoComplete="off"
            autoCapitalize="none"
            spellCheck={false}
            required
            aria-invalid={Boolean(errors.confirmationName)}
            aria-describedby={
              errors.confirmationName
                ? 'delete-team-hint delete-team-error'
                : 'delete-team-hint'
            }
            {...form.register('confirmationName')}
          />

          <p
            id="delete-team-hint"
            className="break-words text-sm text-slate-600"
          >
            Type {team.name} exactly, including capitalization.
          </p>

          {errors.confirmationName && (
            <p
              id="delete-team-error"
              role="alert"
              className="text-sm text-red-700"
            >
              {errors.confirmationName.message}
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
            variant="destructive"
            disabled={busy || !confirmed}
            className="min-h-11"
          >
            {busy ? 'Deleting...' : 'Delete permanently'}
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

export default function DeleteTeamPage({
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
    refetchOnMount: 'always',
    refetchOnWindowFocus: false,
  })

  if (!validId) {
    return <TeamMessage />
  }

  if (team.isPending || team.isFetching) {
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
          Unable to load team
        </h1>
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
    <DeleteTeamForm
      key={`${userId}:${team.data.id}`}
      team={team.data}
      userId={userId}
      onRefresh={() => team.refetch()}
    />
  )
}