/** A context schema as the engine exports it, with every kind of field and some a condition cannot use. */
export const loanSchema = {
    type: 'object',
    properties: {
        applicant: {
            type: 'object',
            properties: {
                age: { type: 'integer' },
                countryCode: { type: 'string' },
                isBlacklisted: { type: 'boolean' },
                nickname: { type: ['string', 'null'] },
                birthDate: { type: 'string', format: 'date' },
                level: { type: 'string', enum: ['Basic', 'Gold'] },
                seenAt: { type: 'string', format: 'date-time' },
                tags: { type: 'array', items: { type: 'string' } },
                anything: true,
            },
            required: ['age', 'countryCode', 'nickname', 'birthDate', 'level', 'seenAt'],
        },
        amount: { type: 'number' },
        guarantor: {
            type: ['object', 'null'],
            properties: { name: { type: 'string' }, partner: { $ref: '#/properties/guarantor' } },
            required: ['name'],
        },
    },
    required: ['applicant', 'amount', 'guarantor'],
};
