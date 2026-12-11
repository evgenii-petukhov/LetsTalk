import {
    beforeEach,
    describe,
    expect,
    it,
    vi,
    type MockedObject,
} from 'vitest';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import {
    AccountDto,
    ApiClient,
    CallSettingsDto,
    ChatDto,
    ImageDto,
    LoginResponseDto,
    MessageDto,
    ProfileDto,
    RtcErrorType,
    StartOutgoingCallDto,
} from '../api-client/api-client';
import * as documents from '../graphql/generated/api';
import { ConnectionDiagnostics } from '../models/connection-diagnostics';
import { UploadImageResponse } from '../protos/file_upload_pb';
import { ApiService } from './api.service';
import { GraphqlApiService } from './graphql-api.service';
import { GraphqlHttpClientService } from './graphql-http-client.service';

describe('GraphqlApiService', () => {
    const sessionMethods = [
        'loginByEmail',
        'logout',
        'refreshSession',
        'generateLoginCode',
    ];
    const chatId = 'chat-1';
    const callId = 'call-1';

    const diagnostics: ConnectionDiagnostics = {
        connectionState: 'connected',
        localCandidateTypes: { host: 1 },
        remoteCandidateTypes: { relay: 2 },
        browser: 'Firefox',
        platform: 'Windows',
    };
    const diagnosticsInput = {
        connectionState: 'connected',
        localCandidateTypes: '{"host":1}',
        remoteCandidateTypes: '{"relay":2}',
        browser: 'Firefox',
        platform: 'Windows',
    };

    const uploadedImage = {
        getId: () => 'image-1',
        getWidth: () => 10,
        getHeight: () => 20,
        getImageFormat: () => 1,
        getFileStorageTypeId: () => 2,
        getSignature: () => 'signature',
    } as unknown as UploadImageResponse;
    const imageInput = {
        id: 'image-1',
        width: 10,
        height: 20,
        imageFormat: 1,
        fileStorageTypeId: 2,
        signature: 'signature',
    };

    let service: GraphqlApiService;
    let execute: ReturnType<typeof vi.fn>;
    let apiClient: MockedObject<ApiClient>;

    beforeEach(() => {
        execute = vi.fn();
        apiClient = {
            emailLogin: vi.fn(),
            logout: vi.fn(),
            refresh: vi.fn(),
            generateLoginCode: vi.fn(),
        } as unknown as MockedObject<ApiClient>;

        TestBed.configureTestingModule({
            providers: [
                GraphqlApiService,
                { provide: ApiClient, useValue: apiClient },
                { provide: GraphqlHttpClientService, useValue: { execute } },
            ],
        });

        service = TestBed.inject(GraphqlApiService);
    });

    it('should override every method of ApiService except the session ones', () => {
        const all = Object.getOwnPropertyNames(ApiService.prototype).filter(
            (name) => name !== 'constructor',
        );
        const overridden = Object.getOwnPropertyNames(
            GraphqlApiService.prototype,
        );

        expect(
            all.filter(
                (name) =>
                    !sessionMethods.includes(name) &&
                    !overridden.includes(name),
            ),
        ).toEqual([]);
        expect(
            sessionMethods.filter((name) => overridden.includes(name)),
        ).toEqual([]);
    });

    it('should keep the session operations on REST', async () => {
        const response = new LoginResponseDto({ success: true });
        apiClient.emailLogin.mockReturnValue(of(response));
        apiClient.logout.mockReturnValue(of(undefined));
        apiClient.refresh.mockReturnValue(of(undefined));
        apiClient.generateLoginCode.mockReturnValue(of({} as never));

        await expect(service.loginByEmail('a@example.com', 1234)).resolves.toBe(
            response,
        );
        await service.logout();
        await service.refreshSession();
        await service.generateLoginCode('a@example.com');

        expect(apiClient.logout).toHaveBeenCalled();
        expect(apiClient.refresh).toHaveBeenCalled();
        expect(apiClient.generateLoginCode).toHaveBeenCalled();
        expect(execute).not.toHaveBeenCalled();
    });

    it('should read the chats', async () => {
        execute.mockResolvedValue({
            chats: [{ id: chatId, chatName: null, image: null }],
        });

        const chats = await service.getChats();

        expect(execute).toHaveBeenCalledWith(documents.ChatsDocument);
        expect(chats[0]).toBeInstanceOf(ChatDto);
        expect(chats[0].id).toBe(chatId);
        expect(chats[0].chatName).toBeUndefined();
        expect(chats[0].image).toBeUndefined();
    });

    it('should read the accounts', async () => {
        execute.mockResolvedValue({
            accounts: [{ id: '2', image: { id: 'i', fileStorageTypeId: 1 } }],
        });

        const accounts = await service.getAccounts();

        expect(execute).toHaveBeenCalledWith(documents.AccountsDocument);
        expect(accounts[0]).toBeInstanceOf(AccountDto);
        expect(accounts[0].image).toBeInstanceOf(ImageDto);
    });

    it.each([
        [0, 0],
        [undefined, 0],
        [3, 3],
    ])('should read page %s of the messages', async (pageIndex, page) => {
        execute.mockResolvedValue({
            messages: [{ id: 'm', text: null, linkPreview: null, created: 5 }],
        });

        const messages = await service.getMessages(chatId, pageIndex as number);

        expect(execute).toHaveBeenCalledWith(documents.MessagesDocument, {
            chatId,
            page,
        });
        expect(messages[0]).toBeInstanceOf(MessageDto);
        expect(messages[0].text).toBeUndefined();
        expect(messages[0].linkPreview).toBeUndefined();
        expect(messages[0].created).toBe(5);
    });

    it('should read the profile', async () => {
        execute.mockResolvedValue({
            profile: { firstName: 'Ann', photoUrl: null },
        });

        const profile = await service.getProfile();

        expect(execute).toHaveBeenCalledWith(documents.ProfileDocument);
        expect(profile).toBeInstanceOf(ProfileDto);
        expect(profile.photoUrl).toBeUndefined();
    });

    it('should read the call settings', async () => {
        execute.mockResolvedValue({
            callSettings: { iceServerConfiguration: 'ice' },
        });

        const settings = await service.getCallSettings();

        expect(execute).toHaveBeenCalledWith(documents.CallSettingsDocument);
        expect(settings).toBeInstanceOf(CallSettingsDto);
        expect(settings.iceServerConfiguration).toBe('ice');
    });

    it.each([
        [uploadedImage, imageInput],
        [undefined, undefined],
    ])('should save the profile', async (image, expected) => {
        execute.mockResolvedValue({ updateProfile: { firstName: 'Ann' } });

        const profile = await service.saveProfile('Ann', 'Lee', image);

        expect(execute).toHaveBeenCalledWith(documents.UpdateProfileDocument, {
            input: { firstName: 'Ann', lastName: 'Lee', image: expected },
        });
        expect(profile.firstName).toBe('Ann');
    });

    it.each([
        [uploadedImage, imageInput],
        [undefined, undefined],
    ])('should send a message', async (image, expected) => {
        execute.mockResolvedValue({ sendMessage: { id: 'm' } });

        const message = await service.sendMessage(chatId, 'hello', image);

        expect(execute).toHaveBeenCalledWith(documents.SendMessageDocument, {
            input: { chatId, text: 'hello', image: expected },
        });
        expect(message).toBeInstanceOf(MessageDto);
    });

    it('should create an individual chat', async () => {
        execute.mockResolvedValue({ createIndividualChat: { id: chatId } });

        const chat = await service.createIndividualChat('2');

        expect(execute).toHaveBeenCalledWith(
            documents.CreateIndividualChatDocument,
            { input: { accountId: '2' } },
        );
        expect(chat.id).toBe(chatId);
    });

    it('should mark a message as read', async () => {
        execute.mockResolvedValue({ markAsRead: true });

        await expect(service.markAsRead(chatId, 'm')).resolves.toBeUndefined();

        expect(execute).toHaveBeenCalledWith(documents.MarkAsReadDocument, {
            chatId,
            messageId: 'm',
        });
    });

    it('should start an outgoing call', async () => {
        execute.mockResolvedValue({ startOutgoingCall: { callId } });

        const result = await service.startOutgoingCall(
            chatId,
            'offer',
            15,
            true,
            diagnostics,
        );

        expect(execute).toHaveBeenCalledWith(
            documents.StartOutgoingCallDocument,
            {
                input: {
                    chatId,
                    offer: 'offer',
                    iceGatheringElapsedMs: 15,
                    iceGatheringCollectedAll: true,
                    connectionDiagnostics: diagnosticsInput,
                },
            },
        );
        expect(result).toBeInstanceOf(StartOutgoingCallDto);
        expect(result.callId).toBe(callId);
    });

    it('should answer an incoming call', async () => {
        execute.mockResolvedValue({ handleIncomingCall: true });

        await service.handleIncomingCall(
            callId,
            chatId,
            'answer',
            15,
            false,
            // only the fields of the contract may be sent
            { ...diagnostics, extra: 'x' } as ConnectionDiagnostics,
        );

        expect(execute).toHaveBeenCalledWith(
            documents.HandleIncomingCallDocument,
            {
                input: {
                    callId,
                    chatId,
                    answer: 'answer',
                    iceGatheringElapsedMs: 15,
                    iceGatheringCollectedAll: false,
                    connectionDiagnostics: diagnosticsInput,
                },
            },
        );
    });

    it('should report an established connection', async () => {
        execute.mockResolvedValue({ logConnectionEstablished: true });

        await service.logConnectionEstablished(callId, chatId, diagnostics);

        expect(execute).toHaveBeenCalledWith(
            documents.LogConnectionEstablishedDocument,
            {
                input: {
                    callId,
                    chatId,
                    connectionDiagnostics: diagnosticsInput,
                },
            },
        );
    });

    it('should report a WebRTC error', async () => {
        execute.mockResolvedValue({ logRtcError: true });

        await service.logWebRtcError(
            callId,
            chatId,
            diagnostics,
            RtcErrorType.IceServer,
            { code: 1 },
            'message',
            'trace',
        );

        expect(execute).toHaveBeenCalledWith(documents.LogRtcErrorDocument, {
            input: {
                callId,
                chatId,
                connectionDiagnostics: diagnosticsInput,
                errorType: 'IceServer',
                error: '{"code":1}',
                errorMessage: 'message',
                stackTrace: '"trace"',
            },
        });
    });
});
