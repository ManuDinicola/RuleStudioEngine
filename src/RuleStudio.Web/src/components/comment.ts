/** The limits the host has for the comment of a publish or a retire. */
export const maxCommentLength = 2000;

export const isComment = (text: string) => text.trim().length >= 5;
