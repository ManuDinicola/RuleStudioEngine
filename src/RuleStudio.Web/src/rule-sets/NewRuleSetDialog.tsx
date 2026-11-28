import { useMutation, useQueryClient } from '@tanstack/react-query';
import { PlusIcon } from 'lucide-react';
import { useState } from 'react';
import { useNavigate } from 'react-router';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import type { components } from '@/api/schema';
import { Button } from '@/components/ui/button';
import {
    Dialog,
    DialogContent,
    DialogDescription,
    DialogHeader,
    DialogTitle,
    DialogTrigger,
} from '@/components/ui/dialog';
import { strings } from '@/strings';
import { NewRuleSetForm } from './NewRuleSetForm';
import { ruleSetsKey } from './queries';

const text = strings.ruleSets;

/** The button that creates a rule set, and its dialog. The new rule set is opened. */
export function NewRuleSetDialog() {
    const [open, setOpen] = useState(false);
    const navigate = useNavigate();
    const queryClient = useQueryClient();
    const create = useMutation({
        mutationFn: async (body: components['schemas']['NewRuleSet']) =>
            expectData(await api.POST('/api/v1/rule-sets', { body })),
        onSuccess: async (created) => {
            void queryClient.invalidateQueries({ queryKey: ruleSetsKey });
            await navigate(`/rule-sets/${created.id}`);
        },
    });
    // While it is being created the dialog stays: closing would not stop it.
    const change = (next: boolean) => {
        if (!create.isPending) {
            create.reset();
            setOpen(next);
        }
    };
    return (
        <Dialog open={open} onOpenChange={change}>
            <DialogTrigger asChild>
                <Button>
                    <PlusIcon aria-hidden="true" />
                    {text.create}
                </Button>
            </DialogTrigger>
            <DialogContent className="max-h-[calc(100vh-2rem)] overflow-y-auto">
                <DialogHeader>
                    <DialogTitle>{text.newTitle}</DialogTitle>
                    <DialogDescription>{text.newDescription}</DialogDescription>
                </DialogHeader>
                <NewRuleSetForm
                    pending={create.isPending}
                    error={create.error}
                    onSubmit={(body) => {
                        create.mutate(body);
                    }}
                    onCancel={() => {
                        change(false);
                    }}
                />
            </DialogContent>
        </Dialog>
    );
}
