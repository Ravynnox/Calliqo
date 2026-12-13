import { useEffect, useRef } from 'react'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link, useNavigate } from 'react-router'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import {
    ApiError,
    createOrganization,
    createOrganizationRequestSchema,
} from '../../lib/api'
import type {
    CreateOrganizationRequest,
    Session,
} from '../../lib/api'

export default function CreateOrganizationPage({
    session,
}: {
    session: Session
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

    const form = useForm<CreateOrganizationRequest>({
        resolver: zodResolver(createOrganizationRequestSchema),
        defaultValues: {
            organizationName: '',
            teamName: '',
        },
    })

    const mutation = useMutation({
        mutationFn: createOrganization,
        retry: false,
    })

    const busy = form.formState.isSubmitting || mutation.isPending
    const errors = form.formState.errors

    const submit = async (values: CreateOrganizationRequest) => {
        if (inFlight.current) {
            return
        }

        inFlight.current = true
        form.clearErrors('root')

        try {
            const created = await mutation.mutateAsync(values)

            await queryClient.invalidateQueries({
                queryKey: ['teams', session.userId],
            })

            if (active.current) {
                navigate(`/teams/${created.team.id}`, { replace: true })
            }
        } catch (error) {
            if (!active.current) {
                return
            }

            if (error instanceof ApiError && error.status === 401) {
                // The query client returns the application to sign-in.
                return
            }

            let hasFieldErrors = false

            if (error instanceof ApiError && error.status === 400) {
                for (const field of ['organizationName', 'teamName'] as const) {
                    const message = error.problem?.errors?.[field]?.[0]

                    if (message) {
                        form.setError(field, {
                            type: 'server',
                            message,
                        })

                        hasFieldErrors = true
                    }
                }

                if (!hasFieldErrors) {
                    form.setError('root.server', {
                        message:
                            error.problem?.detail ??
                            'Check your details and try again.',
                    })
                }
            } else if (error instanceof ApiError && error.status === 403) {
                form.setError('root.server', {
                    message:
                        'Your account cannot create an organization. Verify your email, then sign out and back in.',
                })
            } else {
                form.setError('root.server', {
                    message:
                        "We couldn't confirm whether your organization was created. Check your teams before trying again.",
                })
            }
        } finally {
            inFlight.current = false
        }
    }

    if (!session.emailVerified) {
        return (
            <section className="max-w-xl space-y-5">
                <h1 className="text-3xl font-bold tracking-tight">
                    Verify your email to continue
                </h1>
                <p className="text-slate-600">
                    Open the verification email from Calliqo. After verifying,
                    sign out and back in to continue.
                </p>
                <Link
                    to="/"
                    className="inline-flex min-h-11 items-center font-medium underline underline-offset-4"
                >
                    Back to teams
                </Link>
            </section>
        )
    }

    return (
        <section className="max-w-2xl space-y-8">
            <Link
                to="/"
                className="inline-flex min-h-11 items-center text-sm font-medium underline underline-offset-4"
            >
                Back to teams
            </Link>

            <div className="space-y-3">
                <h1 className="text-3xl font-bold tracking-tight sm:text-4xl">
                    Create your organization
                </h1>
                <p className="text-slate-600">
                    Give your organization a name and create its first team.
                    You will be the owner of both.
                </p>
            </div>

            <form
                noValidate
                aria-busy={busy}
                onSubmit={(event) => {
                    void form.handleSubmit(submit)(event)
                }}
                className="space-y-6 rounded-2xl border border-slate-200 bg-white p-5 sm:p-8"
            >
                <fieldset disabled={busy} className="space-y-6">
                    <legend className="sr-only">
                        Organization and first team details
                    </legend>

                    <div className="space-y-2">
                        <Label htmlFor="organization-name">
                            Organization name
                        </Label>
                        <Input
                            id="organization-name"
                            className="min-h-11"
                            autoComplete="organization"
                            required
                            maxLength={120}
                            aria-invalid={Boolean(errors.organizationName)}
                            aria-describedby={
                                errors.organizationName
                                    ? 'organization-hint organization-error'
                                    : 'organization-hint'
                            }
                            {...form.register('organizationName')}
                        />
                        <p
                            id="organization-hint"
                            className="text-sm text-slate-600"
                        >
                            For example, Northside Football.
                        </p>
                        {errors.organizationName && (
                            <p
                                id="organization-error"
                                role="alert"
                                className="text-sm text-red-700"
                            >
                                {errors.organizationName.message}
                            </p>
                        )}
                    </div>

                    <div className="space-y-2">
                        <Label htmlFor="team-name">First team name</Label>
                        <Input
                            id="team-name"
                            className="min-h-11"
                            autoComplete="off"
                            required
                            maxLength={120}
                            aria-invalid={Boolean(errors.teamName)}
                            aria-describedby={
                                errors.teamName
                                    ? 'team-hint team-error'
                                    : 'team-hint'
                            }
                            {...form.register('teamName')}
                        />
                        <p id="team-hint" className="text-sm text-slate-600">
                            For example, Northside Wolves.
                        </p>
                        {errors.teamName && (
                            <p
                                id="team-error"
                                role="alert"
                                className="text-sm text-red-700"
                            >
                                {errors.teamName.message}
                            </p>
                        )}
                    </div>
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
                        {busy ? 'Creating...' : 'Create organization and team'}
                    </Button>
                    <Button
                        type="button"
                        variant="outline"
                        disabled={busy}
                        className="min-h-11"
                        onClick={() => navigate('/')}
                    >
                        Cancel
                    </Button>
                </div>
            </form>
        </section>
    )
}