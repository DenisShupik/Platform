<script lang="ts">
	import * as Field from '$lib/components/ui/field'
	import { Input } from '$lib/components/ui/input'
	import * as m from '$lib/paraglide/messages'

	let { id, value = $bindable(), error }: { id: string; value: string; error?: string } = $props()

	const descriptionId = $derived(`${id}-description`)
	const errorId = $derived(`${id}-error`)
</script>

<Field.Field data-invalid={Boolean(error)}>
	<Field.Label for={id}>{m.authorization_valid_until()}</Field.Label>
	<Input
		{id}
		type="datetime-local"
		bind:value
		aria-invalid={Boolean(error)}
		aria-describedby={error ? `${descriptionId} ${errorId}` : descriptionId}
	/>
	<Field.Description id={descriptionId}>
		{m.authorization_valid_until_description()}
	</Field.Description>
	{#if error}<Field.Error id={errorId}>{error}</Field.Error>{/if}
</Field.Field>
