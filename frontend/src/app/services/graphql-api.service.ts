import { inject, Injectable } from '@angular/core';
import {
    AccountDto,
    CallSettingsDto,
    ChatDto,
    ChatDtoBase,
    MessageDto,
    ProfileDto,
    RtcErrorType,
    StartOutgoingCallDto,
} from '../api-client/api-client';
import {
    AccountsDocument,
    CallSettingsDocument,
    ChatsDocument,
    ConnectionDiagnosticsInput,
    CreateIndividualChatDocument,
    HandleIncomingCallDocument,
    ImageInput,
    LogConnectionEstablishedDocument,
    LogRtcErrorDocument,
    MarkAsReadDocument,
    MessagesDocument,
    ProfileDocument,
    SendMessageDocument,
    StartOutgoingCallDocument,
    UpdateProfileDocument,
} from '../graphql/generated/api';
import { nullsToUndefined } from '../helpers/nulls-to-undefined.helper';
import { ConnectionDiagnostics } from '../models/connection-diagnostics';
import { UploadImageResponse } from '../protos/file_upload_pb';
import { ApiService } from './api.service';
import { GraphqlHttpClientService } from './graphql-http-client.service';

// ApiService in GraphQL mode. It overrides every operation except the session ones, which stay REST
// (spec 007, FR-001), and returns the same DTO classes, so state and components do not know the mode.
@Injectable()
export class GraphqlApiService extends ApiService {
    private readonly graphql = inject(GraphqlHttpClientService);

    override async getChats(): Promise<ChatDto[]> {
        const { chats } = await this.graphql.execute(ChatsDocument);
        return chats.map((chat) => ChatDto.fromJS(nullsToUndefined(chat)));
    }

    override async getAccounts(): Promise<AccountDto[]> {
        const { accounts } = await this.graphql.execute(AccountsDocument);
        return accounts.map((account) =>
            AccountDto.fromJS(nullsToUndefined(account)),
        );
    }

    override async getMessages(
        chatId: string,
        pageIndex: number,
    ): Promise<MessageDto[]> {
        const { messages } = await this.graphql.execute(MessagesDocument, {
            chatId,
            page: pageIndex || 0,
        });
        return messages.map((message) =>
            MessageDto.fromJS(nullsToUndefined(message)),
        );
    }

    override async getProfile(): Promise<ProfileDto> {
        const { profile } = await this.graphql.execute(ProfileDocument);
        return ProfileDto.fromJS(nullsToUndefined(profile));
    }

    override async saveProfile(
        firstName: string,
        lastName: string,
        image?: UploadImageResponse,
    ): Promise<ProfileDto> {
        const { updateProfile } = await this.graphql.execute(
            UpdateProfileDocument,
            {
                input: {
                    firstName,
                    lastName,
                    image: this.toImageInput(image),
                },
            },
        );
        return ProfileDto.fromJS(nullsToUndefined(updateProfile));
    }

    override async sendMessage(
        chatId: string,
        text?: string,
        image?: UploadImageResponse,
    ): Promise<MessageDto> {
        const { sendMessage } = await this.graphql.execute(
            SendMessageDocument,
            { input: { chatId, text, image: this.toImageInput(image) } },
        );
        return MessageDto.fromJS(nullsToUndefined(sendMessage));
    }

    override async createIndividualChat(
        accountId: string,
    ): Promise<ChatDtoBase> {
        const { createIndividualChat } = await this.graphql.execute(
            CreateIndividualChatDocument,
            { input: { accountId } },
        );
        return ChatDtoBase.fromJS(nullsToUndefined(createIndividualChat));
    }

    override async markAsRead(
        chatId: string,
        messageId: string,
    ): Promise<void> {
        await this.graphql.execute(MarkAsReadDocument, { chatId, messageId });
    }

    override async startOutgoingCall(
        chatId: string,
        offer: string,
        iceGatheringElapsedMs: number,
        iceGatheringCollectedAll: boolean,
        diagnostics: ConnectionDiagnostics,
    ): Promise<StartOutgoingCallDto> {
        const { startOutgoingCall } = await this.graphql.execute(
            StartOutgoingCallDocument,
            {
                input: {
                    chatId,
                    offer,
                    iceGatheringElapsedMs,
                    iceGatheringCollectedAll,
                    connectionDiagnostics: this.toDiagnosticsInput(diagnostics),
                },
            },
        );
        return StartOutgoingCallDto.fromJS(startOutgoingCall);
    }

    override async handleIncomingCall(
        callId: string,
        chatId: string,
        answer: string,
        iceGatheringElapsedMs: number,
        iceGatheringCollectedAll: boolean,
        diagnostics: ConnectionDiagnostics,
    ): Promise<void> {
        await this.graphql.execute(HandleIncomingCallDocument, {
            input: {
                callId,
                chatId,
                answer,
                iceGatheringElapsedMs,
                iceGatheringCollectedAll,
                connectionDiagnostics: this.toDiagnosticsInput(diagnostics),
            },
        });
    }

    override async logConnectionEstablished(
        callId: string | undefined,
        chatId: string | undefined,
        diagnostics: ConnectionDiagnostics,
    ): Promise<void> {
        await this.graphql.execute(LogConnectionEstablishedDocument, {
            input: {
                callId,
                chatId,
                connectionDiagnostics: this.toDiagnosticsInput(diagnostics),
            },
        });
    }

    override async logWebRtcError(
        callId: string,
        chatId: string,
        diagnostics: ConnectionDiagnostics,
        errorType: RtcErrorType,
        // eslint-disable-next-line @typescript-eslint/no-explicit-any
        error: any,
        errorMessage: string | undefined,
        // eslint-disable-next-line @typescript-eslint/no-explicit-any
        stackTrace: any,
    ): Promise<void> {
        await this.graphql.execute(LogRtcErrorDocument, {
            input: {
                callId,
                chatId,
                connectionDiagnostics: this.toDiagnosticsInput(diagnostics),
                errorType: `${errorType}`,
                error: JSON.stringify(error),
                errorMessage,
                stackTrace: JSON.stringify(stackTrace),
            },
        });
    }

    override async getCallSettings(): Promise<CallSettingsDto> {
        const { callSettings } =
            await this.graphql.execute(CallSettingsDocument);
        return CallSettingsDto.fromJS(nullsToUndefined(callSettings));
    }

    private toImageInput(image?: UploadImageResponse): ImageInput | undefined {
        return image
            ? {
                  id: image.getId(),
                  width: image.getWidth(),
                  height: image.getHeight(),
                  imageFormat: image.getImageFormat(),
                  fileStorageTypeId: image.getFileStorageTypeId(),
                  signature: image.getSignature(),
              }
            : undefined;
    }

    // Field by field: GraphQL refuses an input with a property it does not know
    private toDiagnosticsInput(
        diagnostics: ConnectionDiagnostics,
    ): ConnectionDiagnosticsInput {
        return {
            connectionState: diagnostics.connectionState,
            localCandidateTypes: JSON.stringify(
                diagnostics.localCandidateTypes,
            ),
            remoteCandidateTypes: JSON.stringify(
                diagnostics.remoteCandidateTypes,
            ),
            browser: diagnostics.browser,
            platform: diagnostics.platform,
        };
    }
}
