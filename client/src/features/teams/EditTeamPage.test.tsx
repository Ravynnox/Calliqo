import { QueryClientProvider } from '@tanstack/react-query'
import type { QueryClient } from '@tanstack/react-query'
import {
  act,
  render,
  screen,
  waitFor,
} from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import {
  afterEach,
  beforeEach,
  describe,
  expect,
  it,
  vi,
} from 'vitest'
import App from '../../App'
import type { TeamSummary } from '../../lib/api'
import { createQueryClient } from '../../lib/query-client'

const session = {
  authenticated: true,
  emailVerified: true,
  userId: '33333333-3333-4333-8333-333333333333',
}

const originalTeam: TeamSummary = {
  id: '11111111-1111-4111-8111-111111111111',
  organizationId: '22222222-2222-4222-8222-222222222222',
  organizationName: 'Northside Football',
  name: 'Northside Wolves',
  role: 'Owner',
}

const otherTeam: TeamSummary = {
  ...originalTeam,
  id: '44444444-4444-4444-8444-444444444444',
  name: 'Northside Bears',
}

const detailPath = `/api/v1/teams/${originalTeam.id}`
const renamePath = `${detailPath}/name`
const settingsPath = `/teams/${originalTeam.id}/settings`

let currentTeam: TeamSummary
const clients: QueryClient[] = []
const fetchMock = vi.fn<typeof fetch>()

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: {
      'Content-Type': 'application/json',
    },
  })
}

function defaultResponse(
  input: RequestInfo | URL,
  options?: RequestInit,
): Response {
  const path = String(input)

  if (path === '/api/v1/auth/session') {
    return json(session)
  }

  if (path === '/api/v1/auth/csrf') {
    return json({ requestToken: 'test-csrf-token' })
  }

  if (path === renamePath && options?.method === 'PUT') {
    const body = JSON.parse(String(options.body)) as {
      name: string
    }

    currentTeam = {
      ...currentTeam,
      name: body.name,
    }

    return json(currentTeam)
  }

  if (path === detailPath) {
    return json(currentTeam)
  }

  if (path === '/api/v1/teams') {
    return json([currentTeam, otherTeam])
  }

  return json({}, 404)
}

function renderPage(path = settingsPath) {
  const client = createQueryClient()
  clients.push(client)

  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
  )

  return client
}

function callsTo(path: string) {
  return fetchMock.mock.calls.filter(
    ([input]) => String(input) === path,
  )
}

async function enterName(
  user: ReturnType<typeof userEvent.setup>,
  value = 'Wolves U14',
) {
  const input = await screen.findByRole('textbox', {
    name: 'Team name',
  })

  await user.clear(input)
  await user.type(input, value)

  return input
}

beforeEach(() => {
  currentTeam = { ...originalTeam }
  fetchMock.mockReset()
  fetchMock.mockImplementation(async (input, options) =>
    defaultResponse(input, options),
  )
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => {
  for (const client of clients) {
    client.clear()
  }

  clients.length = 0
  vi.unstubAllGlobals()
})

describe('Team-name editing', () => {
  it('opens from the owner workspace and saves a trimmed name', async () => {
    const user = userEvent.setup()
    renderPage(`/teams/${originalTeam.id}`)

    await user.click(
      await screen.findByRole('link', {
        name: 'Edit team name',
      }),
    )

    expect(
      await screen.findByRole('textbox', {
        name: 'Team name',
      }),
    ).toHaveValue(originalTeam.name)

    await enterName(user, '  Wolves U14  ')
    await user.click(
      screen.getByRole('button', { name: 'Save changes' }),
    )

    expect(
      await screen.findByRole('heading', {
        name: 'Wolves U14',
      }),
    ).toBeInTheDocument()

    const requests = callsTo(renamePath)
    expect(requests).toHaveLength(1)

    const options = requests[0][1]
    expect(options?.method).toBe('PUT')
    expect(options?.credentials).toBe('same-origin')
    expect(options?.cache).toBe('no-store')
    expect(
      new Headers(options?.headers).get('X-CSRF-TOKEN'),
    ).toBe('test-csrf-token')
    expect(JSON.parse(String(options?.body))).toEqual({
      name: 'Wolves U14',
    })

    await user.click(
      screen.getByRole('link', { name: 'Back to teams' }),
    )

    expect(
      await screen.findByRole('heading', {
        name: 'Wolves U14',
      }),
    ).toBeInTheDocument()
    expect(
      screen.getByRole('heading', {
        name: otherTeam.name,
      }),
    ).toBeInTheDocument()
  })

  it.each(['Coach', 'Viewer'] as const)(
    'does not offer editing to a %s',
    async (role) => {
      currentTeam = { ...currentTeam, role }
      const user = userEvent.setup()
      renderPage(`/teams/${originalTeam.id}`)

      await screen.findByRole('heading', {
        name: originalTeam.name,
      })

      expect(
        screen.queryByRole('link', {
          name: 'Edit team name',
        }),
      ).not.toBeInTheDocument()

      await user.click(
        screen.getByRole('link', { name: 'Back to teams' }),
      )
      await user.click(
        await screen.findByRole('link', {
          name: new RegExp(originalTeam.name),
        }),
      )

      // Direct navigation is covered by a separate render below.
      renderPage(settingsPath)

      expect(
        await screen.findByRole('heading', {
          name: 'Team owner permission required',
        }),
      ).toBeInTheDocument()
      expect(
        screen.queryByRole('textbox', { name: 'Team name' }),
      ).not.toBeInTheDocument()
      expect(callsTo('/api/v1/auth/csrf')).toHaveLength(0)
      expect(callsTo(renamePath)).toHaveLength(0)
    },
  )

  it('rejects whitespace before requesting CSRF or saving', async () => {
    const user = userEvent.setup()
    renderPage()

    await enterName(user, '   ')
    await user.click(
      screen.getByRole('button', { name: 'Save changes' }),
    )

    expect(
      await screen.findByText('Enter a team name.'),
    ).toBeInTheDocument()
    expect(callsTo('/api/v1/auth/csrf')).toHaveLength(0)
    expect(callsTo(renamePath)).toHaveLength(0)
  })

  it('retains input when the server rejects the name', async () => {
    fetchMock.mockImplementation(async (input, options) => {
      if (String(input) === renamePath) {
        return json(
          {
            title: 'Invalid request.',
            errors: {
              name: ['That team name is not allowed.'],
            },
          },
          400,
        )
      }

      return defaultResponse(input, options)
    })

    const user = userEvent.setup()
    renderPage()

    const input = await enterName(user)
    await user.click(
      screen.getByRole('button', { name: 'Save changes' }),
    )

    expect(
      await screen.findByText('That team name is not allowed.'),
    ).toBeInTheDocument()
    expect(input).toHaveValue('Wolves U14')
  })

  it('gets fresh CSRF on a deliberate retry after rejection', async () => {
    let tokenCount = 0
    let saveCount = 0

    fetchMock.mockImplementation(async (input, options) => {
      const path = String(input)

      if (path === '/api/v1/auth/csrf') {
        tokenCount += 1
        return json({ requestToken: `token-${tokenCount}` })
      }

      if (path === renamePath) {
        saveCount += 1

        if (saveCount === 1) {
          return json(
            { detail: 'Refresh the page and try again.' },
            400,
          )
        }
      }

      return defaultResponse(input, options)
    })

    const user = userEvent.setup()
    renderPage()

    await enterName(user)
    await user.click(
      screen.getByRole('button', { name: 'Save changes' }),
    )

    await screen.findByText('Refresh the page and try again.')
    expect(callsTo(renamePath)).toHaveLength(1)

    await user.click(
      screen.getByRole('button', { name: 'Save changes' }),
    )

    await screen.findByRole('heading', { name: 'Wolves U14' })

    const requests = callsTo(renamePath)
    expect(requests).toHaveLength(2)
    expect(
      new Headers(requests[0][1]?.headers).get('X-CSRF-TOKEN'),
    ).toBe('token-1')
    expect(
      new Headers(requests[1][1]?.headers).get('X-CSRF-TOKEN'),
    ).toBe('token-2')
  })

  it.each([
    [403, 'Team owner permission required'],
    [404, 'Team unavailable'],
  ] as const)(
    'stops editing after a PUT returns %s',
    async (status, heading) => {
      fetchMock.mockImplementation(async (input, options) => {
        if (String(input) === renamePath) {
          return json({}, status)
        }

        return defaultResponse(input, options)
      })

      const user = userEvent.setup()
      renderPage()

      await enterName(user)
      await user.click(
        screen.getByRole('button', { name: 'Save changes' }),
      )

      expect(
        await screen.findByRole('heading', { name: heading }),
      ).toBeInTheDocument()
      expect(
        screen.queryByRole('textbox', { name: 'Team name' }),
      ).not.toBeInTheDocument()
      expect(callsTo(renamePath)).toHaveLength(1)
    },
  )

  it('hides the form when the selected team is inaccessible', async () => {
    fetchMock.mockImplementation(async (input, options) => {
      if (String(input) === detailPath) {
        return json({}, 404)
      }

      return defaultResponse(input, options)
    })

    renderPage()

    expect(
      await screen.findByRole('heading', {
        name: 'Team unavailable',
      }),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('textbox', { name: 'Team name' }),
    ).not.toBeInTheDocument()
    expect(callsTo('/api/v1/auth/csrf')).toHaveLength(0)
  })

  it.each(['csrf', 'save'] as const)(
    'returns to sign-in when %s reports an expired session',
    async (stage) => {
      fetchMock.mockImplementation(async (input, options) => {
        const path = String(input)
        const deniedPath =
          stage === 'csrf'
            ? '/api/v1/auth/csrf'
            : renamePath

        if (path === deniedPath) {
          return json({}, 401)
        }

        return defaultResponse(input, options)
      })

      const user = userEvent.setup()
      renderPage()

      await enterName(user)
      await user.click(
        screen.getByRole('button', { name: 'Save changes' }),
      )

      expect(
        await screen.findByRole('link', {
          name: 'Sign in or create an account',
        }),
      ).toBeInTheDocument()
      expect(
        screen.queryByRole('textbox', { name: 'Team name' }),
      ).not.toBeInTheDocument()
      expect(callsTo(renamePath)).toHaveLength(
        stage === 'csrf' ? 0 : 1,
      )
    },
  )

  it('prevents duplicate saves and retains input after a network failure', async () => {
    let rejectSave!: (reason?: unknown) => void
    const pendingSave = new Promise<Response>((_, reject) => {
      rejectSave = reject
    })

    fetchMock.mockImplementation(async (input, options) => {
      if (String(input) === renamePath) {
        return pendingSave
      }

      return defaultResponse(input, options)
    })

    const user = userEvent.setup()
    renderPage()

    const input = await enterName(user)
    await user.dblClick(
      screen.getByRole('button', { name: 'Save changes' }),
    )

    await waitFor(() => {
      expect(callsTo(renamePath)).toHaveLength(1)
    })
    expect(
      screen.getByRole('button', { name: 'Saving...' }),
    ).toBeDisabled()

    rejectSave(new TypeError('Network unavailable'))

    expect(
      await screen.findByText(
        "We couldn't confirm the name change. Check the team before trying again.",
      ),
    ).toBeInTheDocument()
    expect(input).toHaveValue('Wolves U14')
    expect(callsTo(renamePath)).toHaveLength(1)
  })

  it('preserves unsaved input when team data refreshes', async () => {
    const user = userEvent.setup()
    const client = renderPage()

    const input = await enterName(user, 'My unsaved name')
    currentTeam = {
      ...currentTeam,
      name: 'A name saved elsewhere',
    }

    await act(async () => {
      await client.refetchQueries({
        queryKey: ['team', session.userId, originalTeam.id],
        exact: true,
      })
    })

    expect(input).toHaveValue('My unsaved name')
    expect(callsTo(renamePath)).toHaveLength(0)
  })

  it('cancels without changing the saved team name', async () => {
    const user = userEvent.setup()
    renderPage()

    await enterName(user, 'Unsaved change')
    await user.click(
      screen.getByRole('button', { name: 'Cancel' }),
    )

    expect(
      await screen.findByRole('heading', {
        name: originalTeam.name,
      }),
    ).toBeInTheDocument()
    expect(callsTo(renamePath)).toHaveLength(0)
  })

  it('rejects an invalid team ID without requesting team data', async () => {
    renderPage('/teams/not-a-guid/settings')

    expect(
      await screen.findByRole('heading', {
        name: 'Team unavailable',
      }),
    ).toBeInTheDocument()

    expect(
      fetchMock.mock.calls.some(([input]) =>
        String(input).startsWith('/api/v1/teams'),
      ),
    ).toBe(false)
  })
})