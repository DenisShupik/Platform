import { defineParams } from '@sveltejs/kit/params'
import { parseCategoryId, parseForumId, parseThreadId } from './lib/utils/value-object.ts'

export const params = defineParams({
	CategoryId: parseCategoryId,
	ForumId: parseForumId,
	ThreadId: parseThreadId
})
