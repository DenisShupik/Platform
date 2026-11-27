<script lang="ts">
	import { Label as FormsnapLabel, type LabelProps } from 'formsnap'
	import { FieldLabel } from '$lib/components/ui/field'
	import type { WithoutChild } from '$lib/utils'

	let { ref = $bindable(null), children, ...restProps }: WithoutChild<LabelProps> = $props()
</script>

<FormsnapLabel bind:ref {...restProps}>
	{#snippet child({ props })}
		<FieldLabel {...props}>
			{@render children?.()}
		</FieldLabel>
	{/snippet}
</FormsnapLabel>
