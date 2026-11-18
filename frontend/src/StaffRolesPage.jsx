import { MutationFeedback, RecordsPanel } from './OperationsControls.jsx'
import { useOperationsMutation } from './useOperationsData.js'

export default function StaffRolesPage() {
  const mutation = useOperationsMutation(() => {})

  async function grant(event) {
    event.preventDefault()
    const form = event.currentTarget
    const fields = Object.fromEntries(new FormData(form))
    if (await mutation.save('/api/staff-roles', 'POST', fields, 'Role assigned. The account can sign in again to use the new role.')) {
      form.reset()
    }
  }

  return (
    <RecordsPanel title="Assign workspace access" description="Choose a role for a registered HUMANAID account.">
      <MutationFeedback mutation={mutation} />
      <form className="operations-form" onSubmit={grant}>
        <label>Account email<input name="email" type="email" required maxLength={256} /></label>
        <div className="operations-field">
          <label htmlFor="assign-role">Role</label>
          <select id="assign-role" name="role"><option>Coordinator</option><option>Volunteer</option></select>
        </div>
        <button className="primary-button" disabled={mutation.busy}>Assign role</button>
      </form>
    </RecordsPanel>
  )
}
