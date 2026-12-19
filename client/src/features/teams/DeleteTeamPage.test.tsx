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
const deletePagePath = `/teams/${originalTeam.id}/delete`
const listKey = ['teams', session.userId]

let selected: TeamSummary
let deleted: boolean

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

function isDelete(
  input: RequestInfo | URL,
  options?: RequestInit,
) {
  return (
    String(input) === detailPath &&
    options?.method === 'DELETE'
  )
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

  if (isDelete(input, options)) {
    deleted = true
    return new Response(null, { status: 204 })
  }

  if (path === detailPath) {
    return deleted ? json({}, 404) : json(selected)
  }

  if (path === `/api/v1/teams/${otherTeam.id}`) {
    return json(otherTeam)
  }

  if (path === '/api/v1/teams') {
    return json(deleted ? [otherTeam] : [selected, otherTeam])
  }

  return json({}, 404)
}

function renderPage(path = deletePagePath) {
  const client = createQueryClient()
  clients.push(client)

  const view = render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
  )

  return { client, ...view }
}

function deleteCalls() {
  return fetchMock.mock.calls.filter(([input, options]) =>
    isDelete(input, options),
  )
}

function csrfCalls() {
  return fetchMock.mock.calls.filter(
    ([input]) => String(input) === '/api/v1/auth/csrf',
  )
}

async function confirm(
  user: ReturnType<typeof userEvent.setup>,
  value = selected.name,
) {
  const input = await screen.findByRole('textbox', {
    name: 'Confirm team name',
  })

  await user.clear(input)
  await user.type(input, value)

  return input
}

beforeEach(() => {
  selected = { ...originalTeam }
  deleted = false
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

describe('Team deletion', () => {
  it('requires the exact name and handles an empty 204 response', async () => {
    const emptyResponse = new Response(null, { status: 204 })
    const readJson = vi.spyOn(emptyResponse, 'json')

    fetchMock.mockImplementation(async (input, options) => {
      if (isDelete(input, options)) {
        deleted = true
        return emptyResponse
      }

      return defaultResponse(input, options)
    })

    const user = userEvent.setup()
    const { client } = renderPage(`/teams/${selected.id}`)

    await user.click(
      await screen.findByRole('link', { name: 'Delete team' }),
    )

    const button = await screen.findByRole('button', {
      name: 'Delete permanently',
    })

    expect(button).toBeDisabled()

    await confirm(user, selected.name.toLowerCase())
    expect(button).toBeDisabled()
    expect(csrfCalls()).toHaveLength(0)
    expect(deleteCalls()).toHaveLength(0)

    await confirm(user)
    expect(button).toBeEnabled()
    await user.click(button)

    await screen.findByRole('heading', { name: 'Your teams' })

    expect(
      await screen.findByRole('heading', {
        name: otherTeam.name,
      }),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('heading', {
        name: originalTeam.name,
      }),
    ).not.toBeInTheDocument()

    expect(deleteCalls()).toHaveLength(1)
    expect(readJson).not.toHaveBeenCalled()

    const options = deleteCalls()[0][1]
    expect(options?.body).toBeUndefined()
    expect(options?.credentials).toBe('same-origin')
    expect(options?.cache).toBe('no-store')
    expect(
      new Headers(options?.headers).get('X-CSRF-TOKEN'),
    ).toBe('test-csrf-token')

    await waitFor(() => {
      expect(
        client.getQueryData([
          'team',
          session.userId,
          originalTeam.id,
        ]),
      ).toBeUndefined()
    })
  })

  it.each(['Coach', 'Viewer'] as const)(
    'hides deletion and blocks the direct page for a %s',
    async (role) => {
      selected = { ...selected, role }
      const view = renderPage(`/teams/${selected.id}`)

      await screen.findByRole('heading', { name: selected.name })

      expect(
        screen.queryByRole('link', { name: 'Delete team' }),
      ).not.toBeInTheDocument()

      view.unmount()
      renderPage()

      await screen.findByRole('heading', {
        name: 'Team owner permission required',
      })

      expect(
        screen.queryByRole('textbox', {
          name: 'Confirm team name',
        }),
      ).not.toBeInTheDocument()
      expect(deleteCalls()).toHaveLength(0)
      expect(csrfCalls()).toHaveLength(0)
    },
  )

  it('cancels without requesting CSRF or deleting', async () => {
    const user = userEvent.setup()
    renderPage()

    await confirm(user)
    await user.click(
      screen.getByRole('button', { name: 'Cancel' }),
    )

    await screen.findByRole('heading', {
      name: originalTeam.name,
    })

    expect(deleteCalls()).toHaveLength(0)
    expect(csrfCalls()).toHaveLength(0)
  })

  it('gets fresh CSRF when the owner deliberately retries a 400', async () => {
    let tokens = 0
    let attempts = 0

    fetchMock.mockImplementation(async (input, options) => {
      if (String(input) === '/api/v1/auth/csrf') {
        tokens += 1
        return json({ requestToken: `token-${tokens}` })
      }

      if (isDelete(input, options)) {
        attempts += 1

        if (attempts === 1) {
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

    await confirm(user)
    await user.click(
      screen.getByRole('button', { name: 'Delete permanently' }),
    )

    await screen.findByText('Refresh the page and try again.')
    expect(deleteCalls()).toHaveLength(1)

    await user.click(
      screen.getByRole('button', { name: 'Delete permanently' }),
    )

    await screen.findByRole('heading', { name: 'Your teams' })

    expect(deleteCalls()).toHaveLength(2)
    expect(
      new Headers(deleteCalls()[0][1]?.headers).get('X-CSRF-TOKEN'),
    ).toBe('token-1')
    expect(
      new Headers(deleteCalls()[1][1]?.headers).get('X-CSRF-TOKEN'),
    ).toBe('token-2')
  })

  it.each(['csrf', 'delete'] as const)(
    'returns to sign-in when %s reports an expired session',
    async (stage) => {
      fetchMock.mockImplementation(async (input, options) => {
        if (
          (stage === 'csrf' &&
            String(input) === '/api/v1/auth/csrf') ||
          (stage === 'delete' && isDelete(input, options))
        ) {
          return json({}, 401)
        }

        return defaultResponse(input, options)
      })

      const user = userEvent.setup()
      renderPage()

      await confirm(user)
      await user.click(
        screen.getByRole('button', { name: 'Delete permanently' }),
      )

      await screen.findByRole('link', {
        name: 'Sign in or create an account',
      })

      expect(deleteCalls()).toHaveLength(
        stage === 'csrf' ? 0 : 1,
      )
    },
  )

  it.each([
    [403, 'Team owner permission required'],
    [404, 'Team unavailable'],
  ] as const)(
    'removes deletion controls after a %s response',
    async (status, heading) => {
      fetchMock.mockImplementation(async (input, options) => {
        if (isDelete(input, options)) {
          return json({}, status)
        }

        return defaultResponse(input, options)
      })

      const user = userEvent.setup()
      renderPage()

      await confirm(user)
      await user.click(
        screen.getByRole('button', { name: 'Delete permanently' }),
      )

      await screen.findByRole('heading', { name: heading })

      expect(
        screen.queryByRole('button', {
          name: 'Delete permanently',
        }),
      ).not.toBeInTheDocument()
      expect(deleteCalls()).toHaveLength(1)
    },
  )

  it('does not show confirmation for an inaccessible team', async () => {
    deleted = true
    renderPage()

    await screen.findByRole('heading', {
      name: 'Team unavailable',
    })

    expect(
      screen.queryByRole('textbox', {
        name: 'Confirm team name',
      }),
    ).not.toBeInTheDocument()
    expect(csrfCalls()).toHaveLength(0)
  })

  it('requires refresh and a new confirmation after a 409', async () => {
    let attempts = 0

    fetchMock.mockImplementation(async (input, options) => {
      if (isDelete(input, options)) {
        attempts += 1

        if (attempts === 1) {
          selected = { ...selected, name: 'Renamed Wolves' }
          return json(
            { detail: 'The team changed. Refresh before retrying.' },
            409,
          )
        }
      }

      return defaultResponse(input, options)
    })

    const user = userEvent.setup()
    renderPage()

    await confirm(user)
    await user.click(
      screen.getByRole('button', { name: 'Delete permanently' }),
    )

    await screen.findByRole('heading', {
      name: 'Refresh team before deleting',
    })

    expect(deleteCalls()).toHaveLength(1)

    await user.click(
      screen.getByRole('button', { name: 'Refresh team' }),
    )

    expect(
      await screen.findByRole('textbox', {
        name: 'Confirm team name',
      }),
    ).toHaveValue('')
    expect(
      screen.getByRole('button', { name: 'Delete permanently' }),
    ).toBeDisabled()

    await confirm(user, 'Renamed Wolves')
    await user.click(
      screen.getByRole('button', { name: 'Delete permanently' }),
    )

    await screen.findByRole('heading', { name: 'Your teams' })
    expect(deleteCalls()).toHaveLength(2)
  })

  it('prevents duplicate requests and checks an uncertain network outcome', async () => {
    let rejectDelete!: (reason?: unknown) => void
    const pending = new Promise<Response>((_, reject) => {
      rejectDelete = reject
    })

    fetchMock.mockImplementation(async (input, options) => {
      if (isDelete(input, options)) {
        return pending
      }

      return defaultResponse(input, options)
    })

    const user = userEvent.setup()
    renderPage()

    await confirm(user)
    await user.dblClick(
      screen.getByRole('button', { name: 'Delete permanently' }),
    )

    await waitFor(() => {
      expect(deleteCalls()).toHaveLength(1)
    })
    expect(
      screen.getByRole('button', { name: 'Deleting...' }),
    ).toBeDisabled()
    expect(
      screen.getByRole('button', { name: 'Cancel' }),
    ).toBeDisabled()

    // The server may have deleted the team before the connection failed.
    deleted = true
    rejectDelete(new TypeError('Connection lost'))

    await screen.findByRole('heading', {
      name: 'Check the team before trying again',
    })

    expect(deleteCalls()).toHaveLength(1)

    await user.click(
      screen.getByRole('button', { name: 'Refresh team' }),
    )

    await screen.findByRole('heading', {
      name: 'Team unavailable',
    })
    expect(deleteCalls()).toHaveLength(1)
  })

  it('preserves the current route when deletion completes after navigation', async () => {
    let finishDelete!: (response: Response) => void
    const pending = new Promise<Response>((resolve) => {
      finishDelete = resolve
    })

    fetchMock.mockImplementation(async (input, options) => {
      if (isDelete(input, options)) {
        return pending
      }

      return defaultResponse(input, options)
    })

    const user = userEvent.setup()
    const { client } = renderPage()

    client.setQueryDefaults(listKey, { gcTime: Infinity })

    await confirm(user)
    await user.click(
      screen.getByRole('button', { name: 'Delete permanently' }),
    )

    await waitFor(() => {
      expect(deleteCalls()).toHaveLength(1)
    })

    await user.click(screen.getByRole('link', { name: 'Calliqo' }))
    await screen.findByRole('heading', { name: 'Your teams' })

    await user.click(
      await screen.findByRole('link', {
        name: new RegExp(otherTeam.name),
      }),
    )

    await screen.findByRole('heading', { name: otherTeam.name })

    await act(async () => {
      deleted = true
      finishDelete(new Response(null, { status: 204 }))
      await pending
    })

    await waitFor(() => {
      expect(
        client.getQueryData<TeamSummary[]>(listKey),
      ).toEqual([otherTeam])
    })

    expect(
      screen.getByRole('heading', { name: otherTeam.name }),
    ).toBeInTheDocument()
  })

  it('rejects an invalid team ID before requesting team data', async () => {
    renderPage('/teams/not-a-guid/delete')

    await screen.findByRole('heading', {
      name: 'Team unavailable',
    })

    expect(
      fetchMock.mock.calls.some(([input]) =>
        String(input).startsWith('/api/v1/teams'),
      ),
    ).toBe(false)
  })

  it('requires a recheck after an unexpected successful status', async () => {
    fetchMock.mockImplementation(async (input, options) => {
      if (isDelete(input, options)) {
        return json({}, 200)
      }

      return defaultResponse(input, options)
    })

    const user = userEvent.setup()
    renderPage()

    await confirm(user)
    await user.click(
      screen.getByRole('button', { name: 'Delete permanently' }),
    )

    await screen.findByRole('heading', {
      name: 'Check the team before trying again',
    })

    expect(deleteCalls()).toHaveLength(1)
    expect(
      screen.queryByRole('button', { name: 'Delete permanently' }),
    ).not.toBeInTheDocument()
  })
})