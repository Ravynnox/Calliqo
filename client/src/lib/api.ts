import { z } from 'zod'

const sessionSchema = z.object({
  authenticated: z.literal(true),
  emailVerified: z.boolean(),
  userId: z.uuid(),
})

const teamSchema = z.object({
  id: z.uuid(),
  organizationId: z.uuid(),
  organizationName: z.string(),
  name: z.string(),
  role: z.enum(['Owner', 'Coach', 'Viewer']),
})

const problemSchema = z.object({
  title: z.string().optional(),
  detail: z.string().optional(),
  errors: z.record(z.string(), z.array(z.string())).optional(),
  traceId: z.string().optional(),
})

const csrfSchema = z.object({
  requestToken: z.string().min(1),
})

const organizationCreatedSchema = z.object({
  organizationId: z.uuid(),
  team: teamSchema,
})

export const createOrganizationRequestSchema = z.object({
  organizationName: z
    .string()
    .max(120, 'Use 120 characters or fewer.')
    .trim()
    .min(1, 'Enter an organization name.'),
  teamName: z
    .string()
    .max(120, 'Use 120 characters or fewer.')
    .trim()
    .min(1, 'Enter a team name.'),
})

export type Session = z.infer<typeof sessionSchema>
export type TeamSummary = z.infer<typeof teamSchema>
export type ProblemDetails = z.infer<typeof problemSchema>
export type CreateOrganizationRequest = z.infer<
  typeof createOrganizationRequestSchema
>

export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails | null

  constructor(
    status: number,
    problem: ProblemDetails | null = null,
  ) {
    super(`API request failed with status ${status}.`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

async function request(
  path: string,
  options: RequestInit = {},
): Promise<Response> {
  const response = await fetch(path, {
    ...options,
    credentials: 'same-origin',
    cache: 'no-store',
  })

  if (!response.ok) {
    let problem: ProblemDetails | null = null

    try {
      const body: unknown = await response.json()
      const parsed = problemSchema.safeParse(body)

      if (parsed.success) {
        problem = parsed.data
      }
    } catch {
      // Error responses may have an empty or non-JSON body.
    }

    throw new ApiError(response.status, problem)
  }

  return response
}

async function requestJson(
  path: string,
  options: RequestInit = {},
): Promise<unknown> {
  const response = await request(path, options)
  const body: unknown = await response.json()
  return body
}

export async function getSession(
  signal?: AbortSignal,
): Promise<Session | null> {
  try {
    return sessionSchema.parse(
      await requestJson('/api/v1/auth/session', { signal }),
    )
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      return null
    }

    throw error
  }
}

export async function getTeams(
  signal?: AbortSignal,
): Promise<TeamSummary[]> {
  return z.array(teamSchema).parse(
    await requestJson('/api/v1/teams', { signal }),
  )
}

export async function getTeam(
  teamId: string,
  signal?: AbortSignal,
): Promise<TeamSummary> {
  const id = z.uuid().parse(teamId)

  return teamSchema.parse(
    await requestJson(`/api/v1/teams/${encodeURIComponent(id)}`, {
      signal,
    }),
  )
}

export async function createOrganization(
  input: CreateOrganizationRequest,
) {
  const request = createOrganizationRequestSchema.parse(input)

  const csrf = csrfSchema.parse(
    await requestJson('/api/v1/auth/csrf'),
  )

  return organizationCreatedSchema.parse(
    await requestJson('/api/v1/organizations', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'X-CSRF-TOKEN': csrf.requestToken,
      },
      body: JSON.stringify(request),
    }),
  )
}

export const renameTeamRequestSchema = z.object({
  name: z
    .string()
    .max(120, 'Use 120 characters or fewer.')
    .trim()
    .min(1, 'Enter a team name.'),
})

export type RenameTeamRequest = z.infer<
  typeof renameTeamRequestSchema
>

export async function renameTeam(
  teamId: string,
  input: RenameTeamRequest,
): Promise<TeamSummary> {
  const id = z.uuid().parse(teamId)
  const request = renameTeamRequestSchema.parse(input)

  const csrf = csrfSchema.parse(
    await requestJson('/api/v1/auth/csrf'),
  )

  return teamSchema.parse(
    await requestJson(
      `/api/v1/teams/${encodeURIComponent(id)}/name`,
      {
        method: 'PUT',
        headers: {
          'Content-Type': 'application/json',
          'X-CSRF-TOKEN': csrf.requestToken,
        },
        body: JSON.stringify(request),
      },
    ),
  )
}

export async function deleteTeam(teamId: string): Promise<void> {
  const id = z.uuid().parse(teamId)

  const csrf = csrfSchema.parse(
    await requestJson('/api/v1/auth/csrf'),
  )

  const response = await request(
    `/api/v1/teams/${encodeURIComponent(id)}`,
    {
      method: 'DELETE',
      headers: {
        'X-CSRF-TOKEN': csrf.requestToken,
      },
    },
  )

  if (response.status !== 204) {
    throw new Error('Unexpected team deletion response.')
  }
}